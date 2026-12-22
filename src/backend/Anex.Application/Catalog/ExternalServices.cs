// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified for models.dev supplier and model selection (2026-12-22).

using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Domain.Catalog;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Catalog;

public interface ISupplierProbe
{
    Task<SupplierHealthResponse> ProbeAsync(Supplier supplier, SupplierCredential credential, CancellationToken cancellationToken = default);
    Task<SupplierHealthResponse> ProbeAsync(PersonalSupplier supplier, CancellationToken cancellationToken = default);
}

public interface IModelsDevCatalog
{
    Task<ModelsDevImportPreview> PreviewAsync(ModelsDevImportPreviewRequest request, CancellationToken cancellationToken = default);
    Task<OperationResponse> ImportAsync(ModelsDevImportRequest request, CancellationToken cancellationToken = default);
}
