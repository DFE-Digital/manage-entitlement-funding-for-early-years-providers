using System.ComponentModel.DataAnnotations;

namespace Dfe.ManageEntitlementFunding.Contracts.Children;

public record CreateChildRequest([Required, StringLength(200), MinLength(1)] string Name);
