namespace Dfe.ManageEntitlementFunding.Domain.Children;

// Spike entity used to prove out EF Core migrations and migration bundles.
public class Child
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string CreatedByUserId { get; set; }
}
