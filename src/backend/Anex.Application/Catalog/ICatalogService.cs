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

using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Employee;
using Anex.Core.Primitives;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Catalog;

public interface ICatalogService
{
    Task<Result<PagedResponse<SupplierSummary>>> GetSuppliersAsync(int page, int pageSize);
    Task<Result<SupplierDetail>> GetSupplierAsync(string id);
    Task<Result<SupplierSummary>> CreateSupplierAsync(CreateSupplierRequest request);
    Task<Result<SupplierSummary>> UpdateSupplierAsync(string id, UpdateSupplierRequest request);
    Task<Result<DeleteResponse>> DeleteSupplierAsync(string id);
    Task<Result<SupplierCredentialSummary>> AddCredentialAsync(CreateSupplierCredentialRequest request);
    Task<Result<SupplierCredentialSummary>> ReplaceCredentialAsync(string id, ReplaceSupplierCredentialRequest request);
    Task<Result<SupplierHealthResponse>> TestSupplierAsync(string id);
    Task<Result<PagedResponse<ModelSummary>>> GetModelsAsync(string? search, string? supplierId, int page, int pageSize);
    Task<Result<PagedResponse<Anex.Contracts.Employee.EmployeeModelSummary>>> GetEmployeeModelsAsync(string? search, string? capability);
    Task<Result<ModelDetail>> GetModelAsync(string id);
    Task<Result<ModelSummary>> CreateModelAsync(CreateModelRequest request);
    Task<Result<ModelSummary>> UpdateModelAsync(string id, UpdateModelRequest request);
    Task<Result<ModelsDevImportPreview>> PreviewModelsDevImportAsync(ModelsDevImportPreviewRequest request);
    Task<Result<OperationResponse>> ImportModelsDevAsync(ModelsDevImportRequest request);
    Task<Result<PagedResponse<PersonalSupplierSummary>>> GetPersonalSuppliersAsync(int page, int pageSize);
    Task<Result<PersonalSupplierDetail>> GetPersonalSupplierAsync(string id);
    Task<Result<PersonalSupplierSummary>> CreatePersonalSupplierAsync(CreatePersonalSupplierRequest request);
    Task<Result<PersonalSupplierSummary>> UpdatePersonalSupplierAsync(string id, UpdatePersonalSupplierRequest request);
    Task<Result<DeleteResponse>> DeletePersonalSupplierAsync(string id);
    Task<Result<SupplierHealthResponse>> TestPersonalSupplierAsync(string id);
}
