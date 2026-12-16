using System.Security.Claims;
using Dfe.ManageEntitlementFunding.Api.Authentication;

namespace Dfe.ManageEntitlementFunding.Tests.Unit.Authentication
{
    [TestClass]
    public sealed class OrganisationClaimTests
    {
        private static ClaimsPrincipal PrincipalWith(params string[] organisationClaims) =>
            new(new ClaimsIdentity(organisationClaims.Select(c => new Claim("organisation", c))));

        [TestMethod]
        public void GetOrganisations_ParsesDfeSignInOrganisationClaim()
        {
            var id = Guid.NewGuid();
            var principal = PrincipalWith($$"""{"id":"{{id}}","name":"Test Nursery","urn":"123456","ukprn":null}""");

            var providers = principal.GetOrganisations();

            var provider = Assert.ContainsSingle(providers);
            Assert.AreEqual(id, provider.ProviderId);
            Assert.AreEqual("Test Nursery", provider.ProviderName);
            Assert.AreEqual("123456", provider.Urn);
        }

        [TestMethod]
        public void GetOrganisations_IgnoresMalformedOrEmptyClaims()
        {
            var principal = PrincipalWith("not json", """{"id":"00000000-0000-0000-0000-000000000000"}""");

            Assert.IsEmpty(principal.GetOrganisations());
        }
    }
}
