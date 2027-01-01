using System.ComponentModel.DataAnnotations;
using Sellevate.Company.Common.Constants;

namespace Sellevate.Company.Features.Companies.Models;

public sealed class UpdateCompanyStatusRequestDto(CompanyStatus? status)
{
    [Required(ErrorMessage = CompanyErrorMessages.CompanyStatusRequired)]
    public CompanyStatus? Status { get; init; } = status;
}
