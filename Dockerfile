# Copyright 2026 Anex contributors
# Licensed under the Apache License, Version 2.0 (the "License");
# you may not use this file except in compliance with the License.
# You may obtain a copy of the License at
# http://www.apache.org/licenses/LICENSE-2.0
# Unless required by applicable law or agreed to in writing, software
# distributed under the License is distributed on an "AS IS" BASIS,
# WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
# See the License for the specific language governing permissions and
# limitations under the License.

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS backend-build
ARG TARGETARCH
WORKDIR /src

COPY Directory.Build.props global.json Anex.slnx ./
COPY src/shared/Anex.Core/Anex.Core.csproj src/shared/Anex.Core/
COPY src/shared/Anex.Contracts/Anex.Contracts.csproj src/shared/Anex.Contracts/
COPY src/shared/Anex.Protocol/Anex.Protocol.csproj src/shared/Anex.Protocol/
COPY src/backend/Anex.Domain/Anex.Domain.csproj src/backend/Anex.Domain/
COPY src/backend/Anex.Application/Anex.Application.csproj src/backend/Anex.Application/
COPY src/backend/Anex.Infrastructure/Anex.Infrastructure.csproj src/backend/Anex.Infrastructure/
COPY src/backend/Anex.Gateway/Anex.Gateway.csproj src/backend/Anex.Gateway/

RUN dotnet restore src/backend/Anex.Gateway/Anex.Gateway.csproj \
    --runtime "linux-${TARGETARCH}" \
    --property:SelfContained=true

COPY src/ ./src/
ARG CONFIGURATION=Release
RUN dotnet publish src/backend/Anex.Gateway/Anex.Gateway.csproj \
    --configuration "$CONFIGURATION" \
    --runtime "linux-${TARGETARCH}" \
    --self-contained true \
    --no-restore \
    --output /app/publish \
    -p:UseAppHost=true \
    -p:DebugType=None \
    -p:DebugSymbols=false \
    && rm -f /app/publish/appsettings.Development.json /app/publish/appsettings.Local.json

FROM node:22-bookworm-slim AS frontend-build
WORKDIR /src/frontend
COPY src/frontend/package.json src/frontend/package-lock.json ./
RUN npm ci
COPY src/frontend/ ./
ARG VITE_API_BASE_URL=""
ARG VITE_API_MODE=live
ARG VITE_OIDC_CLIENT_ID=anex-web
ARG VITE_OIDC_REDIRECT_URI=""
ARG VITE_SIGNALR_URL=""
ARG VITE_ENABLE_DEVELOPMENT_LOGIN=""
ENV VITE_API_BASE_URL="${VITE_API_BASE_URL}" \
    VITE_API_MODE="${VITE_API_MODE}" \
    VITE_OIDC_CLIENT_ID="${VITE_OIDC_CLIENT_ID}" \
    VITE_OIDC_REDIRECT_URI="${VITE_OIDC_REDIRECT_URI}" \
    VITE_SIGNALR_URL="${VITE_SIGNALR_URL}" \
    VITE_ENABLE_DEVELOPMENT_LOGIN="${VITE_ENABLE_DEVELOPMENT_LOGIN}"
RUN npm run build

FROM mcr.microsoft.com/dotnet/runtime-deps:11.0 AS runtime
RUN apt-get update \
    && apt-get install --yes --no-install-recommends ca-certificates curl sqlite3 tar \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app

COPY --from=backend-build /app/publish ./
COPY --from=frontend-build /src/frontend/dist ./wwwroot

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    HostOptions__ShutdownTimeout=00:00:30 \
    Database__Provider=Sqlite \
    Database__ConnectionString=Data\ Source=/data/anex.db \
    Security__DataProtectionKeysDirectory=/data/keys

RUN mkdir -p /data/keys && chown -R app:app /data
USER app
EXPOSE 8080
STOPSIGNAL SIGTERM

HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD curl --fail --silent --show-error --max-time 4 http://127.0.0.1:8080/health/live >/dev/null || exit 1

ENTRYPOINT ["/app/Anex.Gateway"]
