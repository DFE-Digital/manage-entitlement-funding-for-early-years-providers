using Dfe.ManageEntitlementFunding.Contracts.Validation;

namespace Dfe.ManageEntitlementFunding.Contracts.Children;

public record DeleteChildrenRequest([NotEmptyGuids] IEnumerable<Guid> UserIds);
