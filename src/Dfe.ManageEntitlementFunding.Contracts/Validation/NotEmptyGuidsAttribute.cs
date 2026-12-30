using System.ComponentModel.DataAnnotations;

namespace Dfe.ManageEntitlementFunding.Contracts.Validation;

public class NotEmptyGuidsAttribute : ValidationAttribute
{
    public override bool IsValid(object? value)
    {
        if (value is not IEnumerable<Guid> guids)
            return false;

        var hasAny = false;

        foreach (var guid in guids)
        {
            if (guid == Guid.Empty)
                return false;

            hasAny = true;
        }

        return hasAny;
    }
}
