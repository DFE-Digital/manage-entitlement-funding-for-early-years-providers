using Dfe.ManageEntitlementFunding.Api.Authentication;
using Dfe.ManageEntitlementFunding.Api.Children;
using Dfe.ManageEntitlementFunding.Contracts.Children;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dfe.ManageEntitlementFunding.Api.Controllers;

[ApiController]
[Route("/api/children")]
[Authorize]
public class ChildrenController(
  IGetChildrenQueryHandler getChildren,
  ICreateChildCommandHandler createChild,
  IDeleteChildrenCommandHandler deleteChildren) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<ChildResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Unauthorized();
        }

        var children = await getChildren.HandleAsync(new GetChildrenQuery(userId), cancellationToken);

        return Ok(children.Select(c => new ChildResponse(c.Id, c.Name)));
    }

    [HttpPost]
    [ProducesResponseType(typeof(ChildResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(CreateChildRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Unauthorized();
        }

        var child = await createChild.HandleAsync(new CreateChildCommand(userId, request.Name.Trim()), cancellationToken);

        return Created($"/api/children/{child.Id}", new ChildResponse(child.Id, child.Name));
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete([FromBody] DeleteChildrenRequest request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Unauthorized();
        }

        var success = await deleteChildren.HandleAsync(new DeleteChildrenCommand(request.UserIds), cancellationToken);

        if (success)
        {
            return NoContent();
        }

        return NotFound();
    }
}
