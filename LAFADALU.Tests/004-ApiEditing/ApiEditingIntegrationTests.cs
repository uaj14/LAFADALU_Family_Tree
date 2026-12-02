using LafadaluFamilyTree.Controllers;
using LafadaluFamilyTree.Contracts;
using LafadaluFamilyTree.Data;
using LafadaluFamilyTree.Models;
using LafadaluFamilyTree.Security;
using LAFADALU.Services;
using LAFADALU.Services.FamilyGraph;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using System.Security.Claims;

namespace LAFADALU.Tests.ApiEditing;

public sealed class ApiEditingIntegrationTests {
    private const long TestTreeId = 1;

    [Fact]
    public async Task TreeEndpoints_CreateReadUpdateAndDeleteTree() {
        await using var context = await CreateDbContextAsync();
        var creatorId = await context.Users
            .OrderBy(user => user.Id)
            .Select(user => user.Id)
            .FirstAsync();
        var controller = CreateController(context);
        controller.ControllerContext = new ControllerContext {
            HttpContext = new DefaultHttpContext {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, creatorId.ToString())],
                    "test"))
            }
        };
        long? createdTreeId = null;

        try {
            var createResult = await controller.CreateTree(
                new CreateTreeRequest {
                    Name = "API tree CRUD integration test",
                    Description = "Temporary tree used to verify tree CRUD endpoints"
                },
                CancellationToken.None);
            var created = Assert.IsType<TreeResponse>(
                Assert.IsType<CreatedResult>(createResult.Result).Value);
            createdTreeId = created.Id;
            var adminMembershipCount = await context.Database.SqlQuery<int>(
                $"""SELECT count(*)::int AS "Value" FROM public.user_family_tree WHERE user_id = {creatorId} AND tree_id = {created.Id} AND role = 'admin'""")
                .SingleAsync();
            Assert.Equal(1, adminMembershipCount);

            var readResult = await controller.GetTree(
                created.Id,
                CancellationToken.None);
            Assert.Equal(created, Assert.IsType<OkObjectResult>(readResult).Value);

            var updateResult = await controller.UpdateTree(
                created.Id,
                new UpdateTreeRequest {
                    Name = "Updated API tree CRUD integration test",
                    Description = "Updated temporary tree"
                },
                CancellationToken.None);
            var updated = Assert.IsType<TreeResponse>(
                Assert.IsType<OkObjectResult>(updateResult).Value);
            Assert.Equal("Updated API tree CRUD integration test", updated.Name);

            var listResult = await controller.GetTrees(CancellationToken.None);
            Assert.Contains(
                Assert.IsType<OkObjectResult>(listResult.Result).Value as IReadOnlyList<TreeResponse> ?? [],
                tree => tree.Id == created.Id);
        }
        finally {
            if (createdTreeId is not null) {
                var deleteResult = await controller.DeleteTree(
                    createdTreeId.Value,
                    CancellationToken.None);
                Assert.IsType<NoContentResult>(deleteResult);
            }
        }
    }

    [Fact]
    public async Task TreeAuthorization_RequiresMembershipAndEnforcesRoles() {
        await using var context = await CreateDbContextAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var filter = new TreeMembershipAuthorizationFilter(context);

        var unauthenticated = await AuthorizeAsyncForTest(
            filter,
            context,
            TestTreeId,
            null,
            "GetTree",
            "GET");
        Assert.IsType<UnauthorizedResult>(unauthenticated.Result);
        Assert.False(unauthenticated.NextCalled);

        var nonmemberController = new TreeDataController(context) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, "999999")],
                        "test"))
                }
            }
        };
        var nonmemberTrees = await nonmemberController.GetTrees(CancellationToken.None);
        Assert.Empty(
            Assert.IsType<OkObjectResult>(nonmemberTrees.Result).Value
                as IReadOnlyList<TreeResponse> ?? []);

        async Task<FilterOutcome> AuthorizeAsync(long userId, string action, string method) {
            var httpContext = new DefaultHttpContext {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                    "test"))
            };
            httpContext.Request.Method = method;
            var routeData = new RouteData();
            routeData.Values["action"] = action;
            routeData.Values["treeId"] = TestTreeId.ToString();
            var actionContext = new ActionContext(httpContext, routeData, new ActionDescriptor());
            var controller = CreateController(context);
            var filters = new List<IFilterMetadata>();
            var executingContext = new ActionExecutingContext(
                actionContext,
                filters,
                new Dictionary<string, object?> { ["treeId"] = TestTreeId },
                controller);
            var nextCalled = false;
            ActionExecutionDelegate next = () => {
                nextCalled = true;
                return Task.FromResult(new ActionExecutedContext(
                    actionContext,
                    filters,
                    controller));
            };

            await filter.OnActionExecutionAsync(executingContext, next);
            return new FilterOutcome(executingContext.Result, nextCalled);
        }

        var nonmember = await AuthorizeAsync(999999, "GetTree", "GET");
        Assert.IsType<NotFoundResult>(nonmember.Result);
        Assert.False(nonmember.NextCalled);

        var authentication = new RecordingAuthenticationService();
        using var services = new ServiceCollection()
            .AddSingleton<IAuthenticationService>(authentication)
            .BuildServiceProvider();
        var loginController = new AuthController(
            context,
            new PasswordService(),
            NullLogger<AuthController>.Instance) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext { RequestServices = services }
            }
        };
        var login = await loginController.Login(
            new LoginRequest("test@test.ca", "pass"),
            CancellationToken.None);
        Assert.IsType<OkObjectResult>(login);
        Assert.NotNull(authentication.SignedInPrincipal);
        var ownerTrees = await new TreeDataController(context) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext {
                    User = authentication.SignedInPrincipal!
                }
            }
        }.GetTrees(CancellationToken.None);
        Assert.Contains(
            Assert.IsType<OkObjectResult>(ownerTrees.Result).Value
                as IReadOnlyList<TreeResponse> ?? [],
            tree => tree.Id == 1);
        Assert.Contains(
            Assert.IsType<OkObjectResult>(ownerTrees.Result).Value
                as IReadOnlyList<TreeResponse> ?? [],
            tree => tree.Id == 2);

        var foreignMemberId = await context.FamilyMembers
            .Where(member => member.FamilyTreeId == 2)
            .Select(member => member.Id)
            .FirstAsync();
        await context.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM public.user_family_tree WHERE user_id = 1 AND tree_id = 2");
        var foreignTreeContext = new DefaultHttpContext {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, "1")],
                "test"))
        };
        foreignTreeContext.Request.Method = "PUT";
        var foreignRoute = new RouteData();
        foreignRoute.Values["action"] = "PutFamilyMember";
        foreignRoute.Values["id"] = foreignMemberId.ToString();
        var foreignAction = new ActionContext(foreignTreeContext, foreignRoute, new ActionDescriptor());
        var legacyMembersController = new FamilyMembersController(context);
        var foreignExecutingContext = new ActionExecutingContext(
            foreignAction,
            [],
            new Dictionary<string, object?> {
                ["id"] = foreignMemberId,
                ["request"] = new FamilyMember { FamilyTreeId = TestTreeId }
            },
            legacyMembersController);
        var foreignNextCalled = false;
        await filter.OnActionExecutionAsync(
            foreignExecutingContext,
            () => {
                foreignNextCalled = true;
                return Task.FromResult(new ActionExecutedContext(
                    foreignAction,
                    [],
                    legacyMembersController));
            });
        Assert.IsType<NotFoundResult>(foreignExecutingContext.Result);
        Assert.False(foreignNextCalled);

        foreach (var role in new[] { "viewer", "editor", "admin" }) {
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE public.user_family_tree SET role = {role}::public.tree_role WHERE user_id = 1 AND tree_id = {TestTreeId}");

            var read = await AuthorizeAsync(1, "GetTree", "GET");
            Assert.Null(read.Result);
            Assert.True(read.NextCalled);

            var write = await AuthorizeAsync(1, "UpdateMember", "PUT");
            if (role == "viewer") {
                Assert.IsType<ForbidResult>(write.Result);
                Assert.False(write.NextCalled);
            }
            else {
                Assert.Null(write.Result);
                Assert.True(write.NextCalled);
            }

            var deleteTree = await AuthorizeAsync(1, "DeleteTree", "DELETE");
            if (role == "admin") {
                Assert.Null(deleteTree.Result);
                Assert.True(deleteTree.NextCalled);
            }
            else {
                Assert.IsType<ForbidResult>(deleteTree.Result);
                Assert.False(deleteTree.NextCalled);
            }
        }

        Assert.All(
            new[] {
                typeof(TreeDataController),
                typeof(FamilyGraphController),
                typeof(FamilyTreesController),
                typeof(FamilyMembersController),
                typeof(ParentChildController),
                typeof(MarriagesController)
            },
            controllerType => {
                Assert.NotNull(controllerType.GetCustomAttributes(
                    typeof(AuthorizeAttribute),
                    inherit: true).SingleOrDefault());
                Assert.NotNull(controllerType.GetCustomAttributes(
                    typeof(ServiceFilterAttribute),
                    inherit: true).SingleOrDefault());
            });
    }

    private static async Task<FilterOutcome> AuthorizeAsyncForTest(
        TreeMembershipAuthorizationFilter filter,
        FamilyTreeDbContext context,
        long treeId,
        long? userId,
        string action,
        string method) {
        var httpContext = new DefaultHttpContext();
        if (userId is not null) {
            httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString())],
                "test"));
        }
        httpContext.Request.Method = method;
        var routeData = new RouteData();
        routeData.Values["action"] = action;
        routeData.Values["treeId"] = treeId.ToString();
        var actionContext = new ActionContext(httpContext, routeData, new ActionDescriptor());
        var controller = new TreeDataController(context);
        var filters = new List<IFilterMetadata>();
        var executingContext = new ActionExecutingContext(
            actionContext,
            filters,
            new Dictionary<string, object?> { ["treeId"] = treeId },
            controller);
        var nextCalled = false;
        ActionExecutionDelegate next = () => {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(actionContext, filters, controller));
        };
        await filter.OnActionExecutionAsync(executingContext, next);
        return new FilterOutcome(executingContext.Result, nextCalled);
    }

    [Fact]
    public async Task GraphApi_ReturnsGraphRelationshipsAndNotFoundForInvalidResources() {
        await using var context = await CreateDbContextAsync();
        var controller = new FamilyGraphController(
            new FamilyRelationsDataLoader(context),
            new FamilyGraphDataGenerator(),
            new FamilyRelationsIdentifier(),
            context);
        var expectedMemberCount = await context.FamilyMembers.CountAsync(
            member => member.FamilyTreeId == TestTreeId && !member.IsArchived);
        var graphResult = Assert.IsType<OkObjectResult>(
            await controller.GetFamilyGraph(TestTreeId));
        var graph = Assert.IsType<FamilyGraphData>(graphResult.Value);
        Assert.Equal(expectedMemberCount, graph.Nodes.Count);
        Assert.NotEmpty(graph.Links);
        Assert.All(graph.Nodes, node => Assert.Equal(TestTreeId, node.FamilyTreeId));

        Assert.IsType<NotFoundResult>(
            await controller.GetFamilyGraph(long.MaxValue));
        var foreignMemberId = await context.FamilyMembers
            .Where(member => member.FamilyTreeId == 2)
            .Select(member => member.Id)
            .FirstAsync();
        Assert.IsType<NotFoundObjectResult>(
            await controller.GetFamilyGraph(TestTreeId, foreignMemberId));

        var greatGreatGrandchild = Assert.Single(
            Assert.IsType<OkObjectResult>(
                (await controller.GetRelationships(TestTreeId, 1, CancellationToken.None)).Result)
                .Value as IReadOnlyList<FamilyRelationshipResponse> ?? [],
            result => result.MemberId == 31);
        Assert.Equal("Great-Great-Grandson", greatGreatGrandchild.Label);
        Assert.Equal(4, greatGreatGrandchild.Lineage);

        var inLaw = Assert.Single(
            Assert.IsType<OkObjectResult>(
                (await controller.GetRelationships(TestTreeId, 7, CancellationToken.None)).Result)
                .Value as IReadOnlyList<FamilyRelationshipResponse> ?? [],
            result => result.MemberId == 6);
        Assert.Equal("Paternal Uncle (by marriage)", inLaw.Label);
        Assert.Equal("in_law", inLaw.Category);
        Assert.Equal("paternal", inLaw.Side);
        Assert.True(inLaw.IsInLaw);

        var emptyTree = new FamilyTree {
            CreatedBy = 1,
            Name = $"EmptyGraphTest{Guid.NewGuid():N}"
        };
        context.FamilyTrees.Add(emptyTree);
        await context.SaveChangesAsync();
        try {
            var emptyGraphResult = Assert.IsType<OkObjectResult>(
                await controller.GetFamilyGraph(emptyTree.Id));
            var emptyGraph = Assert.IsType<FamilyGraphData>(emptyGraphResult.Value);
            Assert.Empty(emptyGraph.Nodes);
            Assert.Empty(emptyGraph.Links);
        }
        finally {
            context.FamilyTrees.Remove(emptyTree);
            await context.SaveChangesAsync();
        }

        var parent = new FamilyMember {
            FamilyTreeId = TestTreeId,
            FirstName = $"ApiAdoptiveParent{Guid.NewGuid():N}",
            LastName = "ApiTest",
            Gender = GenderEnum.Female
        };
        var child = new FamilyMember {
            FamilyTreeId = TestTreeId,
            FirstName = $"ApiAdoptiveChild{Guid.NewGuid():N}",
            LastName = "ApiTest",
            Gender = GenderEnum.Male
        };
        context.FamilyMembers.AddRange(parent, child);
        await context.SaveChangesAsync();
        var parentLink = new ParentChild {
            FamilyTreeId = TestTreeId,
            ParentId = parent.Id,
            ChildId = child.Id,
            Type = ParentChildType.Adoptive
        };
        context.ParentChildren.Add(parentLink);
        await context.SaveChangesAsync();

        try {
            var relationships = await controller.GetRelationships(
                TestTreeId,
                child.Id,
                CancellationToken.None);
            var parentRelationship = Assert.Single(
                Assert.IsType<OkObjectResult>(relationships.Result).Value
                    as IReadOnlyList<FamilyRelationshipResponse> ?? [],
                result => result.MemberId == parent.Id);
            Assert.Equal("Mother", parentRelationship.Label);
            Assert.Equal("parent", parentRelationship.Category);
            Assert.True(parentRelationship.IsAdoptive);

            var pairwise = await controller.GetRelationship(
                TestTreeId,
                child.Id,
                parent.Id,
                CancellationToken.None);
            var pairwiseRelationship = Assert.IsType<FamilyRelationshipResponse>(
                Assert.IsType<OkObjectResult>(pairwise.Result).Value);
            Assert.Equal(parentRelationship, pairwiseRelationship);

            Assert.IsType<NotFoundResult>(
                (await controller.GetRelationships(
                    TestTreeId,
                    long.MaxValue,
                    CancellationToken.None)).Result);
        }
        finally {
            context.ParentChildren.Remove(parentLink);
            context.FamilyMembers.RemoveRange(parent, child);
            await context.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task TreeDataApi_CreatesReadsUpdatesAndDeletesMembersAndRelationships() {
        await using var context = await CreateDbContextAsync();
        var controller = new TreeDataController(context);
        var createdMemberIds = new List<long>();

        try {
            async Task<FamilyMember> CreateMemberAsync(string firstName, GenderEnum gender) {
                var result = await controller.CreateMember(
                    TestTreeId,
                    new CreateTreeMemberRequest {
                        FirstName = firstName,
                        LastName = "ApiCrudTest",
                        Gender = gender
                    },
                    CancellationToken.None);
                var member = Assert.IsType<TreeMemberResponse>(
                    Assert.IsType<CreatedAtActionResult>(result.Result).Value);
                createdMemberIds.Add(member.Id);
                return await context.FamilyMembers.SingleAsync(row => row.Id == member.Id);
            }

            var parent = await CreateMemberAsync($"ApiParent{Guid.NewGuid():N}", GenderEnum.Male);
            var child = await CreateMemberAsync($"ApiChild{Guid.NewGuid():N}", GenderEnum.Female);
            var spouse = await CreateMemberAsync($"ApiSpouse{Guid.NewGuid():N}", GenderEnum.Unspecified);
            Assert.IsType<OkObjectResult>(
                (await controller.GetMember(TestTreeId, parent.Id, CancellationToken.None)).Result);
            var updatedMember = await controller.UpdateMember(
                TestTreeId,
                parent.Id,
                new UpdateTreeMemberRequest {
                    FirstName = "ApiParentUpdated",
                    LastName = "ApiCrudTest",
                    Gender = GenderEnum.Male
                },
                CancellationToken.None);
            Assert.Equal(
                "ApiParentUpdated",
                Assert.IsType<TreeMemberResponse>(
                    Assert.IsType<OkObjectResult>(updatedMember.Result).Value).FirstName);

            var parentLink = await controller.CreateParentLink(
                TestTreeId,
                new CreateParentLinkRequest(parent.Id, child.Id, ParentChildType.Biological),
                CancellationToken.None);
            Assert.IsType<CreatedResult>(parentLink.Result);
            Assert.Contains(
                Assert.IsType<OkObjectResult>(
                    (await controller.GetParentLinks(TestTreeId, CancellationToken.None)).Result).Value
                    as IReadOnlyList<ParentLinkResponse> ?? [],
                link => link.ParentId == parent.Id && link.ChildId == child.Id);

            var updatedLink = await controller.UpdateParentLink(
                TestTreeId,
                parent.Id,
                child.Id,
                new UpdateParentLinkRequest(ParentChildType.Adoptive),
                CancellationToken.None);
            Assert.Equal(
                ParentChildType.Adoptive,
                Assert.IsType<ParentLinkResponse>(
                    Assert.IsType<OkObjectResult>(updatedLink.Result).Value).Type);

            var marriage = await controller.CreateMarriage(
                TestTreeId,
                new CreateMarriageRequest(child.Id, spouse.Id, null, null),
                CancellationToken.None);
            Assert.IsType<CreatedResult>(marriage.Result);
            var marriedOn = new DateOnly(2020, 1, 2);
            var divorcedOn = new DateOnly(2024, 3, 4);
            var updatedMarriage = await controller.UpdateMarriage(
                TestTreeId,
                child.Id,
                spouse.Id,
                new UpdateMarriageRequest(marriedOn, divorcedOn),
                CancellationToken.None);
            var updatedMarriageResponse = Assert.IsType<MarriageResponse>(
                Assert.IsType<OkObjectResult>(updatedMarriage.Result).Value);
            Assert.Equal(marriedOn, updatedMarriageResponse.DateMarried);
            Assert.Equal(divorcedOn, updatedMarriageResponse.DateDivorced);
            Assert.Contains(
                Assert.IsType<OkObjectResult>(
                    (await controller.GetMarriages(TestTreeId, CancellationToken.None)).Result).Value
                    as IReadOnlyList<MarriageResponse> ?? [],
                value => value.Spouse1Id == child.Id && value.Spouse2Id == spouse.Id);

            Assert.IsType<NoContentResult>(await controller.DeleteParentLink(
                TestTreeId,
                parent.Id,
                child.Id,
                CancellationToken.None));
            Assert.IsType<NoContentResult>(await controller.DeleteMarriage(
                TestTreeId,
                child.Id,
                spouse.Id,
                CancellationToken.None));

            foreach (var memberId in createdMemberIds) {
                Assert.IsType<NoContentResult>(await controller.DeleteMember(
                    TestTreeId,
                    memberId,
                    CancellationToken.None));
            }
            createdMemberIds.Clear();
        }
        finally {
            if (createdMemberIds.Count > 0) {
                var links = await context.ParentChildren
                    .Where(link =>
                        createdMemberIds.Contains(link.ParentId) ||
                        createdMemberIds.Contains(link.ChildId))
                    .ToListAsync();
                var marriages = await context.Marriages
                    .Where(marriage =>
                        createdMemberIds.Contains(marriage.Spouse1Id) ||
                        createdMemberIds.Contains(marriage.Spouse2Id))
                    .ToListAsync();
                var members = await context.FamilyMembers
                    .Where(member => createdMemberIds.Contains(member.Id))
                    .ToListAsync();
                context.ParentChildren.RemoveRange(links);
                context.Marriages.RemoveRange(marriages);
                context.FamilyMembers.RemoveRange(members);
                await context.SaveChangesAsync();
            }
        }
    }

    private sealed record FilterOutcome(IActionResult? Result, bool NextCalled);

    private sealed class RecordingAuthenticationService : IAuthenticationService {
        public ClaimsPrincipal? SignedInPrincipal { get; private set; }

        public Task<AuthenticateResult> AuthenticateAsync(
            HttpContext context,
            string? scheme) =>
            Task.FromResult(AuthenticateResult.NoResult());

        public Task ChallengeAsync(
            HttpContext context,
            string? scheme,
            AuthenticationProperties? properties) =>
            throw new NotSupportedException();

        public Task ForbidAsync(
            HttpContext context,
            string? scheme,
            AuthenticationProperties? properties) =>
            throw new NotSupportedException();

        public Task SignInAsync(
            HttpContext context,
            string? scheme,
            ClaimsPrincipal principal,
            AuthenticationProperties? properties) {
            SignedInPrincipal = principal;
            context.User = principal;
            return Task.CompletedTask;
        }

        public Task SignOutAsync(
            HttpContext context,
            string? scheme,
            AuthenticationProperties? properties) =>
            Task.CompletedTask;
    }

    [Fact]
    public async Task TestUser_HasExpectedCredentialsAndOwnsTestTree() {
        await using var context = await CreateDbContextAsync();
        var user = await context.Users.SingleAsync(candidate => candidate.Id == 1);
        var tree = await context.FamilyTrees.SingleAsync(candidate => candidate.Id == TestTreeId);
        var adminMembershipCount = await context.Database.SqlQuery<int>(
            $"""SELECT count(*)::int AS "Value" FROM public.user_family_tree WHERE user_id = {user.Id} AND tree_id = {TestTreeId} AND role = 'admin'""")
            .SingleAsync();

        Assert.Equal("test@test.ca", user.Email);
        Assert.True(new PasswordService().Verify(user, "pass"));
        Assert.Equal(user.Id, tree.CreatedBy);
        Assert.Equal(1, adminMembershipCount);
    }

    [Fact]
    public async Task TreeTwo_ContainsFamilyCopiesAndSpecifiedCrossFamilyLinks() {
        await using var context = await CreateDbContextAsync();
        const long treeId = 2;

        var members = await context.FamilyMembers
            .Where(member => member.FamilyTreeId == treeId)
            .ToListAsync();
        var parentLinks = await context.ParentChildren
            .Where(link => link.FamilyTreeId == treeId)
            .ToListAsync();
        var marriages = await context.Marriages
            .Where(marriage => marriage.FamilyTreeId == treeId)
            .ToListAsync();
        var tree = await context.FamilyTrees.SingleAsync(candidate => candidate.Id == treeId);
        var membersById = members.ToDictionary(member => member.Id);
        var familyNamesById = members.ToDictionary(member => member.Id, member => member.LastName);

        Assert.Equal(124, members.Count);
        Assert.Equal(62, members.Count(member => member.LastName == "Family1"));
        Assert.Equal(62, members.Count(member => member.LastName == "Family2"));
        Assert.Equal(
            members.Where(member => member.LastName == "Family1")
                .Select(member => member.FirstName)
                .Order(),
            members.Where(member => member.LastName == "Family2")
                .Select(member => member.FirstName)
                .Order());
        Assert.Equal(62, parentLinks.Count(link =>
            familyNamesById[link.ParentId] == "Family1"));
        Assert.Equal(60, parentLinks.Count(link =>
            familyNamesById[link.ParentId] == "Family2"));
        Assert.Equal(122, parentLinks.Count);
        Assert.Equal(31, marriages.Count(marriage =>
            familyNamesById[marriage.Spouse1Id] == "Family1"));
        Assert.Equal(62, marriages.Count);
        Assert.Equal(1, tree.CreatedBy);

        var crossFamilyLinks = parentLinks
            .Where(link => familyNamesById[link.ParentId] != familyNamesById[link.ChildId])
            .ToList();
        Assert.Equal(2, crossFamilyLinks.Count);
        var crossFamilyRelationships = crossFamilyLinks
            .Select(link =>
                $"{membersById[link.ParentId].FirstName}>{membersById[link.ChildId].FirstName}:{link.Type}")
            .Order()
            .ToArray();
        Assert.Equal(
            new[] {
                "G4-15-F>G5-2-F-Spouse:Biological",
                "G4-16-M-Spouse>G5-2-F-Spouse:Biological"
            },
            crossFamilyRelationships);
        Assert.All(parentLinks.Except(crossFamilyLinks), link =>
            Assert.Equal(familyNamesById[link.ParentId], familyNamesById[link.ChildId]));
        Assert.All(marriages, marriage =>
            Assert.Equal(familyNamesById[marriage.Spouse1Id], familyNamesById[marriage.Spouse2Id]));

        var family1ParentLinks = parentLinks
            .Where(link =>
                familyNamesById[link.ParentId] == "Family1" &&
                familyNamesById[link.ChildId] == "Family1")
            .Select(link =>
                $"{membersById[link.ParentId].FirstName}>{membersById[link.ChildId].FirstName}:{link.Type}")
            .Order()
            .ToArray();
        var family2ParentLinks = parentLinks
            .Where(link =>
                familyNamesById[link.ParentId] == "Family2" &&
                familyNamesById[link.ChildId] == "Family2")
            .Select(link =>
                $"{membersById[link.ParentId].FirstName}>{membersById[link.ChildId].FirstName}:{link.Type}")
            .Order()
            .ToArray();
        Assert.Equal(family1ParentLinks, family2ParentLinks);

        static string MarriageSignature(
            Marriage marriage,
            IReadOnlyDictionary<long, FamilyMember> membersById) {
            var firstName1 = membersById[marriage.Spouse1Id].FirstName;
            var firstName2 = membersById[marriage.Spouse2Id].FirstName;
            return string.CompareOrdinal(firstName1, firstName2) < 0
                ? $"{firstName1}|{firstName2}"
                : $"{firstName2}|{firstName1}";
        }

        var family1Marriages = marriages
            .Where(marriage => familyNamesById[marriage.Spouse1Id] == "Family1")
            .Select(marriage => MarriageSignature(marriage, membersById))
            .Order()
            .ToArray();
        var family2Marriages = marriages
            .Where(marriage => familyNamesById[marriage.Spouse1Id] == "Family2")
            .Select(marriage => MarriageSignature(marriage, membersById))
            .Order()
            .ToArray();
        Assert.Equal(family1Marriages, family2Marriages);
    }

    [Fact]
    public async Task UpdateTree_ChangesAndRestoresTreeDetails() {
        // Verify the tree update endpoint changes its name and description, then
        // restore both original values through the same endpoint.
        await using var context = await CreateDbContextAsync();
        var tree = await context.FamilyTrees.SingleAsync(t => t.Id == TestTreeId);
        var originalName = tree.Name;
        var originalDescription = tree.Description;
        var controller = CreateController(context);
        var editedName = $"{originalName} [edit integration test]";
        const string editedDescription = "Temporary API edit test value";

        try {
            var result = await controller.UpdateTree(
                TestTreeId,
                new UpdateTreeRequest {
                    Name = editedName,
                    Description = editedDescription
                },
                CancellationToken.None);

            var response = Assert.IsType<TreeResponse>(
                Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal(editedName, response.Name);
            Assert.Equal(editedDescription, response.Description);
        }
        finally {
            var restored = await controller.UpdateTree(
                TestTreeId,
                new UpdateTreeRequest {
                    Name = originalName,
                    Description = originalDescription
                },
                CancellationToken.None);

            Assert.IsType<OkObjectResult>(restored);
        }
    }

    [Fact]
    public async Task UpdateMember_ChangesAndRestoresMemberDetails() {
        // Verify the member update endpoint changes the first active member's
        // name while preserving the original member data for restoration.
        await using var context = await CreateDbContextAsync();
        var member = await context.FamilyMembers
            .Where(m => m.FamilyTreeId == TestTreeId && !m.IsArchived)
            .OrderBy(m => m.Id)
            .FirstAsync();
        var original = new UpdateTreeMemberRequest {
            FirstName = member.FirstName,
            LastName = member.LastName,
            Gender = member.Gender,
            BirthDate = member.BirthDate,
            DeathDate = member.DeathDate,
            PhotoUrl = member.PhotoUrl,
            Biography = member.Biography
        };
        var edited = original with { FirstName = $"{original.FirstName} [edit]" };
        var controller = CreateController(context);

        try {
            var result = await controller.UpdateMember(
                TestTreeId,
                member.Id,
                edited,
                CancellationToken.None);

            var response = Assert.IsType<TreeMemberResponse>(
                Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal(edited.FirstName, response.FirstName);
        }
        finally {
            var restored = await controller.UpdateMember(
                TestTreeId,
                member.Id,
                original,
                CancellationToken.None);

            Assert.IsType<OkObjectResult>(restored);
        }
    }

    [Fact]
    public async Task UpdateParentLink_ChangesAndRestoresRelationshipType() {
        // Switch an existing parent-child link between Biological and Adoptive,
        // verify the response, and then restore its original relationship type.
        await using var context = await CreateDbContextAsync();
        var link = await context.ParentChildren
            .Where(candidate => candidate.FamilyTreeId == TestTreeId)
            .OrderBy(candidate => candidate.ParentId)
            .ThenBy(candidate => candidate.ChildId)
            .FirstAsync();
        var originalType = link.Type;
        var editedType = originalType == ParentChildType.Biological
            ? ParentChildType.Adoptive
            : ParentChildType.Biological;
        var controller = CreateController(context);

        try {
            var result = await controller.UpdateParentLink(
                TestTreeId,
                link.ParentId,
                link.ChildId,
                new UpdateParentLinkRequest(editedType),
                CancellationToken.None);

            var response = Assert.IsType<ParentLinkResponse>(
                Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal(editedType, response.Type);
        }
        finally {
            var restored = await controller.UpdateParentLink(
                TestTreeId,
                link.ParentId,
                link.ChildId,
                new UpdateParentLinkRequest(originalType),
                CancellationToken.None);

            Assert.IsType<OkObjectResult>(restored);
        }
    }

    [Fact]
    public async Task UpdateMarriage_ChangesAndRestoresMarriageDates() {
        // Set an existing marriage's dates to temporary values, verify both
        // dates in the response, and restore the original dates afterward.
        await using var context = await CreateDbContextAsync();
        var marriage = await context.Marriages
            .Where(candidate => candidate.FamilyTreeId == TestTreeId)
            .OrderBy(candidate => candidate.Spouse1Id)
            .ThenBy(candidate => candidate.Spouse2Id)
            .FirstAsync();
        var original = new UpdateMarriageRequest(
            marriage.DateMarried,
            marriage.DateDivorced);
        var edited = new UpdateMarriageRequest(
            new DateOnly(1900, 1, 1),
            new DateOnly(1901, 1, 1));
        var controller = CreateController(context);

        try {
            var result = await controller.UpdateMarriage(
                TestTreeId,
                marriage.Spouse1Id,
                marriage.Spouse2Id,
                edited,
                CancellationToken.None);

            var response = Assert.IsType<MarriageResponse>(
                Assert.IsType<OkObjectResult>(result).Value);
            Assert.Equal(edited.DateMarried, response.DateMarried);
            Assert.Equal(edited.DateDivorced, response.DateDivorced);
        }
        finally {
            var restored = await controller.UpdateMarriage(
                TestTreeId,
                marriage.Spouse1Id,
                marriage.Spouse2Id,
                original,
                CancellationToken.None);

            Assert.IsType<OkObjectResult>(restored);
        }
    }

    [Fact]
    public async Task CreateParentLink_RejectsPairAlreadyMarriedInEitherDirection() {
        await using var context = await CreateDbContextAsync();
        var marriage = await context.Marriages
            .Where(candidate => candidate.FamilyTreeId == TestTreeId)
            .OrderBy(candidate => candidate.Spouse1Id)
            .ThenBy(candidate => candidate.Spouse2Id)
            .FirstAsync();
        var controller = CreateController(context);

        var forward = await controller.CreateParentLink(
            TestTreeId,
            new CreateParentLinkRequest(
                marriage.Spouse1Id,
                marriage.Spouse2Id,
                ParentChildType.Biological),
            CancellationToken.None);
        var reverse = await controller.CreateParentLink(
            TestTreeId,
            new CreateParentLinkRequest(
                marriage.Spouse2Id,
                marriage.Spouse1Id,
                ParentChildType.Biological),
            CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(forward);
        Assert.IsType<ConflictObjectResult>(reverse);
    }

    [Fact]
    public async Task CreateMarriage_RejectsPairAlreadyParentAndChildInEitherDirection() {
        await using var context = await CreateDbContextAsync();
        var parentLink = await context.ParentChildren
            .Where(candidate => candidate.FamilyTreeId == TestTreeId)
            .OrderBy(candidate => candidate.ParentId)
            .ThenBy(candidate => candidate.ChildId)
            .FirstAsync();
        var controller = CreateController(context);

        var forward = await controller.CreateMarriage(
            TestTreeId,
            new CreateMarriageRequest(
                parentLink.ParentId,
                parentLink.ChildId,
                null,
                null),
            CancellationToken.None);
        var reverse = await controller.CreateMarriage(
            TestTreeId,
            new CreateMarriageRequest(
                parentLink.ChildId,
                parentLink.ParentId,
                null,
                null),
            CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(forward);
        Assert.IsType<ConflictObjectResult>(reverse);
    }

    [Fact]
    public async Task CreateParentLink_RejectsExistingParentChildPairInReverseDirection() {
        await using var context = await CreateDbContextAsync();
        var parentLink = await context.ParentChildren
            .Where(candidate => candidate.FamilyTreeId == TestTreeId)
            .OrderBy(candidate => candidate.ParentId)
            .ThenBy(candidate => candidate.ChildId)
            .FirstAsync();
        var controller = CreateController(context);

        var result = await controller.CreateParentLink(
            TestTreeId,
            new CreateParentLinkRequest(
                parentLink.ChildId,
                parentLink.ParentId,
                ParentChildType.Biological),
            CancellationToken.None);

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task Database_RejectsMarriageForExistingParentChildPair() {
        await using var context = await CreateDbContextAsync();
        var parentLink = await context.ParentChildren
            .Where(candidate => candidate.FamilyTreeId == TestTreeId)
            .OrderBy(candidate => candidate.ParentId)
            .ThenBy(candidate => candidate.ChildId)
            .FirstAsync();

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => context.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO public.marriages (spouse1_id, spouse2_id, family_tree_id) VALUES ({parentLink.ChildId}, {parentLink.ParentId}, {TestTreeId})"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal("family_pair_single_relationship", exception.ConstraintName);
    }

    [Fact]
    public async Task Database_RejectsParentChildPairForExistingMarriage() {
        await using var context = await CreateDbContextAsync();
        var marriage = await context.Marriages
            .Where(candidate => candidate.FamilyTreeId == TestTreeId)
            .OrderBy(candidate => candidate.Spouse1Id)
            .ThenBy(candidate => candidate.Spouse2Id)
            .FirstAsync();

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => context.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO public.parent_child (parent_id, child_id, type, family_tree_id) VALUES ({marriage.Spouse2Id}, {marriage.Spouse1Id}, 'biological'::public.parent_child_type, {TestTreeId})"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal("family_pair_single_relationship", exception.ConstraintName);
    }

    [Fact]
    public async Task Database_RejectsParentChildPairInReverseDirection() {
        await using var context = await CreateDbContextAsync();
        var parentLink = await context.ParentChildren
            .Where(candidate => candidate.FamilyTreeId == TestTreeId)
            .OrderBy(candidate => candidate.ParentId)
            .ThenBy(candidate => candidate.ChildId)
            .FirstAsync();

        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => context.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO public.parent_child (parent_id, child_id, type, family_tree_id) VALUES ({parentLink.ChildId}, {parentLink.ParentId}, 'biological'::public.parent_child_type, {TestTreeId})"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal("family_pair_single_relationship", exception.ConstraintName);
    }

    [Fact]
    public async Task CreateParentLink_RejectsLinkThatWouldCreateCycle() {
        await using var context = await CreateDbContextAsync();
        var memberIds = await CreateParentChildChainAsync(context);
        var controller = CreateController(context);

        try {
            var result = await controller.CreateParentLink(
                TestTreeId,
                new CreateParentLinkRequest(
                    memberIds[2],
                    memberIds[0],
                    ParentChildType.Biological),
                CancellationToken.None);

            var conflict = Assert.IsType<ConflictObjectResult>(result);
            Assert.Equal(
                "This parent-child link would create a cycle in the family tree.",
                conflict.Value);
            Assert.Equal(2, await context.ParentChildren.CountAsync(link =>
                link.FamilyTreeId == TestTreeId &&
                memberIds.Contains(link.ParentId) &&
                memberIds.Contains(link.ChildId)));
        }
        finally {
            await RemoveParentChildChainAsync(context, memberIds);
        }
    }

    [Fact]
    public async Task CompatibilityEndpoint_RejectsParentChildCycle() {
        await using var context = await CreateDbContextAsync();
        var memberIds = await CreateParentChildChainAsync(context);
        var controller = new ParentChildController(context);

        try {
            var result = await controller.PostParentChild(
                new ParentChild {
                    FamilyTreeId = TestTreeId,
                    ParentId = memberIds[2],
                    ChildId = memberIds[0],
                    Type = ParentChildType.Biological
                },
                CancellationToken.None);

            var conflict = Assert.IsType<ConflictObjectResult>(result.Result);
            Assert.Equal(
                "This parent-child link would create a cycle in the family tree.",
                conflict.Value);
        }
        finally {
            await RemoveParentChildChainAsync(context, memberIds);
        }
    }

    [Fact]
    public async Task Database_RejectsParentChildLinkThatWouldCreateCycle() {
        await using var context = await CreateDbContextAsync();
        var memberIds = await CreateParentChildChainAsync(context);

        try {
            var exception = await Assert.ThrowsAsync<PostgresException>(
                () => context.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO public.parent_child (parent_id, child_id, type, family_tree_id) VALUES ({memberIds[2]}, {memberIds[0]}, 'biological'::public.parent_child_type, {TestTreeId})"));

            Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
            Assert.Equal("parent_child_acyclic", exception.ConstraintName);
        }
        finally {
            await RemoveParentChildChainAsync(context, memberIds);
        }
    }

    private static async Task<long[]> CreateParentChildChainAsync(
        FamilyTreeDbContext context) {
        var members = Enumerable.Range(1, 3)
            .Select(index => new FamilyMember {
                FamilyTreeId = TestTreeId,
                FirstName = $"CycleTest{Guid.NewGuid():N}",
                LastName = $"Member{index}",
                Gender = GenderEnum.Unspecified
            })
            .ToArray();
        context.FamilyMembers.AddRange(members);
        await context.SaveChangesAsync();

        context.ParentChildren.AddRange(
            new ParentChild {
                FamilyTreeId = TestTreeId,
                ParentId = members[0].Id,
                ChildId = members[1].Id,
                Type = ParentChildType.Biological
            },
            new ParentChild {
                FamilyTreeId = TestTreeId,
                ParentId = members[1].Id,
                ChildId = members[2].Id,
                Type = ParentChildType.Biological
            });
        await context.SaveChangesAsync();
        return members.Select(member => member.Id).ToArray();
    }

    private static async Task RemoveParentChildChainAsync(
        FamilyTreeDbContext context,
        long[] memberIds) {
        var links = await context.ParentChildren
            .Where(link =>
                memberIds.Contains(link.ParentId) ||
                memberIds.Contains(link.ChildId))
            .ToListAsync();
        context.ParentChildren.RemoveRange(links);

        var members = await context.FamilyMembers
            .Where(member => memberIds.Contains(member.Id))
            .ToListAsync();
        context.FamilyMembers.RemoveRange(members);
        await context.SaveChangesAsync();
    }

    // Seeded user 1 is the admin of test tree 1 (see README).
    private static TreeDataController CreateController(FamilyTreeDbContext context, long userId = 1) =>
        new(context) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                        "test"))
                }
            }
        };

    private static async Task<FamilyTreeDbContext> CreateDbContextAsync() {
        var applicationDirectory = FindApplicationDirectory();
        var configuration = TestDatabaseConfiguration.Build(applicationDirectory);

        var connectionString =
            configuration.GetConnectionString("DefaultConnection");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        var options = new DbContextOptionsBuilder<FamilyTreeDbContext>()
            .UseNpgsql(
                connectionString!,
                npgsqlOptions => {
                    npgsqlOptions.MapEnum<GenderEnum>("gender");
                    npgsqlOptions.MapEnum<ParentChildType>("parent_child_type");
                    npgsqlOptions.MapEnum<MemberVisibility>("member_visibility");
                    npgsqlOptions.MapEnum<TreeRole>("tree_role");
                    npgsqlOptions.MapEnum<InvitationStatus>("invitation_status");
                })
            .Options;

        return new FamilyTreeDbContext(options);
    }

    private static string FindApplicationDirectory() {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null) {
            if (File.Exists(Path.Combine(current.FullName, "appsettings.json")))
                return current.FullName;

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate appsettings.json for API editing integration tests.");
    }
}
