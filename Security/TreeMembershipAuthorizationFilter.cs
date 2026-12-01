using System.Globalization;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace LafadaluFamilyTree.Security;

public sealed class TreeMembershipAuthorizationFilter : IAsyncActionFilter
{
    private readonly FamilyTreeDbContext _context;

    public TreeMembershipAuthorizationFilter(FamilyTreeDbContext context)
    {
        _context = context;
    }

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var controller = context.Controller.GetType().Name;
        var action = context.RouteData.Values["action"]?.ToString();
        if (IsUnscopedAction(controller, action))
        {
            await next();
            return;
        }

        var userId = TreeMembership.GetUserId(context.HttpContext.User);
        if (userId is null)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var treeId = await ResolveTreeIdAsync(context, controller);
        if (treeId is null)
        {
            context.Result = new NotFoundResult();
            return;
        }

        var roles = await _context.Database.SqlQuery<string>(
                $"""SELECT role::text AS "Value" FROM public.user_family_tree WHERE user_id = {userId.Value} AND tree_id = {treeId.Value}""")
            .ToListAsync(context.HttpContext.RequestAborted);
        var role = roles.SingleOrDefault();
        if (role is null)
        {
            context.Result = new NotFoundResult();
            return;
        }

        var requiresAdmin = IsTreeAdministrationAction(controller, action);
        var requiresWrite = !HttpMethods.IsGet(context.HttpContext.Request.Method);
        var allowed = requiresAdmin
            ? role == "admin"
            : !requiresWrite || role is "editor" or "admin";

        if (!allowed)
        {
            context.Result = new ForbidResult();
            return;
        }

        await next();
    }

    private async Task<long?> ResolveTreeIdAsync(
        ActionExecutingContext context,
        string? controller)
    {
        if (TryGetLong(context.ActionArguments, "treeId", out var treeId) ||
            TryGetLong(context.RouteData.Values, "treeId", out treeId) ||
            TryGetLong(context.HttpContext.Request.Query, "treeId", out treeId))
        {
            return treeId;
        }

        if (controller == "FamilyTreesController" &&
            (TryGetLong(context.ActionArguments, "id", out treeId) ||
             TryGetLong(context.RouteData.Values, "id", out treeId)))
        {
            return treeId;
        }

        if (controller == "FamilyMembersController" &&
            (TryGetLong(context.ActionArguments, "id", out var memberId) ||
             TryGetLong(context.RouteData.Values, "id", out memberId)))
        {
            return await _context.FamilyMembers
                .Where(member => member.Id == memberId)
                .Select(member => (long?)member.FamilyTreeId)
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        }

        if (controller == "ParentChildController" &&
            TryGetLong(context.ActionArguments, "parentId", out var parentId) &&
            TryGetLong(context.ActionArguments, "childId", out var childId))
        {
            return await _context.ParentChildren
                .Where(link => link.ParentId == parentId && link.ChildId == childId)
                .Select(link => (long?)link.FamilyTreeId)
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        }

        if (controller == "MarriagesController" &&
            TryGetLong(context.ActionArguments, "spouse1Id", out var spouse1Id) &&
            TryGetLong(context.ActionArguments, "spouse2Id", out var spouse2Id))
        {
            return await _context.Marriages
                .Where(marriage =>
                    marriage.Spouse1Id == spouse1Id &&
                    marriage.Spouse2Id == spouse2Id)
                .Select(marriage => (long?)marriage.FamilyTreeId)
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
        }

        if (TryGetTreeIdFromBody(context.ActionArguments.Values, out treeId))
        {
            return treeId;
        }

        return null;
    }

    private static bool IsUnscopedAction(string? controller, string? action) =>
        (controller, action) is
            ("TreeDataController", "GetTrees") or
            ("TreeDataController", "CreateTree") or
            ("FamilyTreesController", "GetFamilyTrees") or
            ("FamilyTreesController", "PostFamilyTree");

    private static bool IsTreeAdministrationAction(string? controller, string? action) =>
        (controller, action) is
            ("TreeDataController", "UpdateTree") or
            ("TreeDataController", "DeleteTree") or
            ("FamilyTreesController", "PutFamilyTree") or
            ("FamilyTreesController", "DeleteFamilyTree");

    private static bool TryGetTreeIdFromBody(
        IEnumerable<object?> values,
        out long treeId)
    {
        foreach (var value in values)
        {
            switch (value)
            {
                case FamilyMember member when member.FamilyTreeId > 0:
                    treeId = member.FamilyTreeId;
                    return true;
                case ParentChild parentChild when parentChild.FamilyTreeId > 0:
                    treeId = parentChild.FamilyTreeId;
                    return true;
                case Marriage marriage when marriage.FamilyTreeId > 0:
                    treeId = marriage.FamilyTreeId;
                    return true;
            }
        }

        treeId = 0;
        return false;
    }

    private static bool TryGetLong(
        IDictionary<string, object?> values,
        string name,
        out long value)
    {
        if (values.TryGetValue(name, out var candidate) &&
            TryParseLong(candidate?.ToString(), out value))
            return true;

        value = 0;
        return false;
    }

    private static bool TryGetLong(
        RouteValueDictionary values,
        string name,
        out long value)
    {
        if (values.TryGetValue(name, out var candidate) &&
            TryParseLong(candidate?.ToString(), out value))
            return true;

        value = 0;
        return false;
    }

    private static bool TryGetLong(
        IQueryCollection values,
        string name,
        out long value)
    {
        if (values.TryGetValue(name, out var candidate) &&
            TryParseLong(candidate.ToString(), out value))
            return true;

        value = 0;
        return false;
    }

    private static bool TryParseLong(string? candidate, out long value) =>
        long.TryParse(
            candidate,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out value);

}
