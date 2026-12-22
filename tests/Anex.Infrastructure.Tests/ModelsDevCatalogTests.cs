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

using System.Net;
using System.Text;
using Anex.Application.Common;
using Anex.Contracts.Catalog;
using Anex.Domain.Catalog;
using Anex.Infrastructure.External;
using Anex.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using ContractsModelProtocol = Anex.Contracts.Catalog.ModelProtocol;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Infrastructure.Tests;

public sealed class ModelsDevCatalogTests
{
    private const string Catalog = """
        {
          "openai": {
            "id": "openai",
            "name": "OpenAI",
            "api": "https://api.openai.com/v1",
            "npm": "@ai-sdk/openai",
            "doc": "https://platform.openai.com/docs",
            "models": {
              "gpt-test": {
                "id": "gpt-test",
                "name": "GPT Test",
                "description": "Test model",
                "tool_call": true,
                "structured_output": true,
                "modalities": { "input": ["text", "image"], "output": ["text"] },
                "limit": { "context": 128000, "output": 8192 },
                "cost": { "input": 2.5, "output": 10, "currency": "USD" }
              },
              "text-embedding-test": {
                "id": "text-embedding-test",
                "name": "Embedding Test",
                "limit": { "context": 8192, "output": 512 },
                "cost": { "input": 0.1, "output": 0, "currency": "USD" }
              }
            }
          },
          "anthropic": {
            "id": "anthropic",
            "name": "Anthropic",
            "api": "https://api.anthropic.com",
            "npm": "@ai-sdk/anthropic",
            "models": {
              "claude-test": {
                "id": "claude-test",
                "name": "Claude Test",
                "tool_call": true,
                "limit": { "context": 200000, "output": 64000 },
                "cost": { "input": 3, "output": 15, "currency": "USD" }
              },
              "gpt-test": {
                "id": "gpt-test",
                "name": "GPT Test on Anthropic",
                "limit": { "context": 128000, "output": 8192 },
                "cost": { "input": 2.5, "output": 10, "currency": "USD" }
              }
            }
          },
          "unsupported": {
            "id": "unsupported",
            "name": "Unsupported",
            "models": {}
          }
        }
        """;

    [Fact]
    public async Task PreviewReturnsSelectableMetadataAndPerMillionPrices()
    {
        await using var context = CreateContext();
        var catalog = CreateCatalog(context);

        var preview = await catalog.PreviewAsync(new ModelsDevImportPreviewRequest(
            SupplierNames: ["openai"], Page: 1, PageSize: 1));

        var supplier = Assert.Single(preview.Suppliers!);
        Assert.Equal("OpenAI", supplier.Name);
        Assert.Equal("https://api.openai.com/v1", supplier.ApiEndpoint);
        Assert.False(supplier.AlreadyConfigured);
        Assert.Null(supplier.ExistingSupplierId);
        Assert.Equal(2, preview.TotalModelCount);
        var model = Assert.Single(preview.Models!);
        Assert.Equal("gpt-test", model.Id);
        Assert.Equal("GPT Test", model.Name);
        Assert.Equal(ContractsModelProtocol.OpenAiChatCompletions, model.Protocol);
        Assert.Equal(128000, model.ContextLength);
        Assert.Equal(8192, model.MaxOutputTokens);
        Assert.Equal(2.5m, model.InputPrice);
        Assert.Equal(10m, model.OutputPrice);
        Assert.Equal(["text", "vision", "tools", "structured-output"], model.Capabilities);
        Assert.True(model.Supported);
    }

    [Fact]
    public async Task PreviewFiltersSearchAndReportsUnsupportedSuppliers()
    {
        await using var context = CreateContext();
        var catalog = CreateCatalog(context);

        var preview = await catalog.PreviewAsync(new ModelsDevImportPreviewRequest(
            SupplierNames: ["openai", "anthropic", "unsupported"], ModelSearch: "claude", Page: 1, PageSize: 50));

        Assert.Equal(2, preview.Suppliers!.Count);
        Assert.Equal(1, preview.TotalModelCount);
        Assert.Equal("claude-test", Assert.Single(preview.Models!).Id);
        Assert.Contains(preview.Warnings, warning => warning.Contains("without a supported API endpoint"));
    }

    [Fact]
    public async Task ImportHonorsSelectionReusesSupplierAndPreservesCustomEntries()
    {
        await using var context = CreateContext();
        var supplier = new Supplier(Guid.NewGuid(), "OpenAI", ModelProtocol.OpenAiCompletions,
            new Uri("https://custom.openai.invalid/v1"), "BearerToken");
        var custom = new ModelDefinition(Guid.NewGuid(), "custom-model", "Custom Model", supplier.Id,
            ModelProtocol.OpenAiCompletions, "custom-upstream", ModelCapabilities.Text, 8192, 1024);
        context.Suppliers.Add(supplier);
        context.Models.Add(custom);
        await context.SaveChangesAsync();
        var catalog = CreateCatalog(context);
        var preview = await catalog.PreviewAsync(new ModelsDevImportPreviewRequest(
            SupplierNames: ["openai"], Page: 1, PageSize: 50));
        Assert.Equal(supplier.Id.ToString(), Assert.Single(preview.Suppliers!).ExistingSupplierId);

        await catalog.ImportAsync(new ModelsDevImportRequest(preview.PreviewId, true,
            ModelIds: ["openai/gpt-test"]));

        Assert.Single(await context.Suppliers.ToArrayAsync());
        Assert.Equal("https://custom.openai.invalid/v1", (await context.Suppliers.SingleAsync()).Endpoint.ToString().TrimEnd('/'));
        var imported = await context.Models.SingleAsync(model => model.Code == "gpt-test");
        Assert.Equal("GPT Test", imported.DisplayName);
        Assert.Equal(128000, imported.ContextLength);
        Assert.Equal(8192, imported.MaxOutputTokens);
        Assert.Equal("ModelsDev", imported.ConfigurationSource);
        var price = await context.ModelPrices.SingleAsync(item => item.ModelId == imported.Id);
        Assert.Equal(2.5m, price.InputPerMillion);
        Assert.Equal(10m, price.OutputPerMillion);
        Assert.NotNull(await context.Models.SingleAsync(model => model.Id == custom.Id));
        Assert.Equal(2, await context.Models.CountAsync());
    }

    [Fact]
    public async Task ModelExistenceIsScopedToItsSupplier()
    {
        await using var context = CreateContext();
        var openAi = new Supplier(Guid.NewGuid(), "OpenAI", ModelProtocol.OpenAiCompletions,
            new Uri("https://api.openai.com/v1"), "BearerToken");
        var existing = new ModelDefinition(Guid.NewGuid(), "gpt-test", "Existing GPT", openAi.Id,
            ModelProtocol.OpenAiCompletions, "gpt-test", ModelCapabilities.Text, 8192, 1024);
        context.Suppliers.Add(openAi);
        context.Models.Add(existing);
        await context.SaveChangesAsync();
        var catalog = CreateCatalog(context);

        var preview = await catalog.PreviewAsync(new ModelsDevImportPreviewRequest(
            SupplierNames: ["anthropic"], Page: 1, PageSize: 50));
        Assert.False(Assert.Single(preview.Models!, model => model.Id == "gpt-test").AlreadyConfigured);

        await catalog.ImportAsync(new ModelsDevImportRequest(preview.PreviewId, true,
            ModelIds: ["anthropic/gpt-test"]));

        Assert.Equal(2, await context.Models.CountAsync(model => model.Code == "gpt-test"));
        Assert.Equal(2, await context.Suppliers.CountAsync());
    }

    private static SqliteAnexDbContext CreateContext()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite(connection).Options;
        var context = new SqliteAnexDbContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    private static ModelsDevCatalog CreateCatalog(SqliteAnexDbContext context)
    {
        var handler = new CatalogHandler(Catalog);
        var clients = new FakeHttpClientFactory(handler);
        var configuration = new ConfigurationBuilder().Build();
        return new ModelsDevCatalog(new UnitOfWork(context), clients, configuration,
            new TestClock(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            NullLogger<ModelsDevCatalog>.Instance);
    }

    private sealed class CatalogHandler(string content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(content, Encoding.UTF8, "application/json"),
            });
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        private readonly HttpClient _client = new(handler);

        public HttpClient CreateClient(string name) => _client;
    }
}
