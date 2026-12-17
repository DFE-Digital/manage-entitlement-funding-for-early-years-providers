using Dfe.ManageEntitlementFunding.Contracts.Validation;

namespace Dfe.ManageEntitlementFunding.Contracts.Children;

public record DeleteChildrenRequest([NotEmptyGuid] IEnumerable<Guid> UserIds);
