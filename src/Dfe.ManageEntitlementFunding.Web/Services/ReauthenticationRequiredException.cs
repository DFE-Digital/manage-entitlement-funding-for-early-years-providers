namespace Dfe.ManageEntitlementFunding.Web.Services;

using Microsoft.AspNetCore.Authentication;

public sealed class ReauthenticationRequiredException()
    : AuthenticationFailureException("The DfE Sign-in session must be renewed.");
