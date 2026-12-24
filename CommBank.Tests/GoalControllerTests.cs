using CommBank.Controllers;
using CommBank.Services;
using CommBank.Models;
using CommBank.Tests.Fake;
using Microsoft.AspNetCore.Mvc;

namespace CommBank.Tests;

public class GoalControllerTests
{
    private readonly FakeCollections collections;

    public GoalControllerTests()
    {
        collections = new();
    }

    [Fact]
    public async void GetAll()
    {
        // Arrange
        var goals = collections.GetGoals();
        var users = collections.GetUsers();
        IGoalsService goalsService = new FakeGoalsService(goals, goals[0]);
        IUsersService usersService = new FakeUsersService(users, users[0]);
        GoalController controller = new(goalsService, usersService);

        // Act
        var httpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        controller.ControllerContext.HttpContext = httpContext;
        var result = await controller.Get();

        // Assert
        var index = 0;
        foreach (Goal goal in result)
        {
            Assert.IsAssignableFrom<Goal>(goal);
            Assert.Equal(goals[index].Id, goal.Id);
            Assert.Equal(goals[index].Name, goal.Name);
            index++;
        }
    }

    [Fact]
    public async void Get()
    {
        // Arrange
        var goals = collections.GetGoals();
        var users = collections.GetUsers();
        IGoalsService goalsService = new FakeGoalsService(goals, goals[0]);
        IUsersService usersService = new FakeUsersService(users, users[0]);
        GoalController controller = new(goalsService, usersService);

        // Act
        var httpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        controller.ControllerContext.HttpContext = httpContext;
        var result = await controller.Get(goals[0].Id!);

        // Assert
        Assert.IsAssignableFrom<Goal>(result.Value);
        Assert.Equal(goals[0], result.Value);
        Assert.NotEqual(goals[1], result.Value);
    }

    [Fact]
    public async Task GetForUser()
    {
        // Arrange
        const string targetUserId = "62a29c15f4605c4c9fa7f306";
        const string otherUserId = "62a29c15f4605c4c9fa7f399";
        var allGoals = CreateDeterministicGoals(targetUserId, otherUserId);
        var controller = CreateController(allGoals);

        // Act
        var result = await controller.GetForUser(targetUserId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(2, result!.Count);
        Assert.All(result, goal =>
        {
            Assert.IsAssignableFrom<Goal>(goal);
            Assert.Equal(targetUserId, goal.UserId);
        });
        Assert.Equal(new[] { "62a3f587102e921da1253d32", "62a3f5e0102e921da1253d33" }, result.Select(g => g.Id));
        Assert.DoesNotContain(result, g => g.Id == "62a3f62e102e921da1253d34");
        Assert.Equal("🏡", result[0].Icon);
        Assert.Null(result[1].Icon);
    }

    [Fact]
    public async Task GetForUser_SingleGoal_ReturnsOnlyMatchingGoal()
    {
        // Arrange
        const string targetUserId = "62a29c15f4605c4c9fa7f306";
        const string otherUserId = "62a29c15f4605c4c9fa7f399";
        var allGoals = CreateDeterministicGoals(targetUserId, otherUserId);
        var controller = CreateController(allGoals);

        // Act
        var result = await controller.GetForUser(otherUserId);

        // Assert
        Assert.NotNull(result);
        var goal = Assert.Single(result!);
        Assert.Equal("62a3f62e102e921da1253d34", goal.Id);
        Assert.Equal(otherUserId, goal.UserId);
        Assert.Equal("Trip to London", goal.Name);
        Assert.Equal("🚗", goal.Icon);
    }

    [Theory]
    [InlineData("62a29c15f4605c4c9fa7f3aa")] // Existing user with no goals
    [InlineData("62a29c15f4605c4c9fa7f3ff")] // Unknown user ID
    public async Task GetForUser_UserWithoutGoalsOrUnknownId_ReturnsEmptyList(string userId)
    {
        // Arrange
        var allGoals = CreateDeterministicGoals("62a29c15f4605c4c9fa7f306", "62a29c15f4605c4c9fa7f399");
        var controller = CreateController(allGoals);

        // Act
        var result = await controller.GetForUser(userId);

        // Assert
        Assert.NotNull(result);
        Assert.Empty(result!);
    }

    [Fact]
    public async Task GetForUser_IsolatesGoalsBetweenUsers()
    {
        // Arrange
        const string userAId = "62a29c15f4605c4c9fa7f306";
        const string userBId = "62a29c15f4605c4c9fa7f399";
        var allGoals = CreateDeterministicGoals(userAId, userBId);
        var controller = CreateController(allGoals);

        // Act
        var userAGoals = await controller.GetForUser(userAId);
        var userBGoals = await controller.GetForUser(userBId);

        // Assert
        Assert.NotNull(userAGoals);
        Assert.NotNull(userBGoals);
        Assert.All(userAGoals!, g => Assert.Equal(userAId, g.UserId));
        Assert.All(userBGoals!, g => Assert.Equal(userBId, g.UserId));
        Assert.Empty(userAGoals!.Select(g => g.Id).Intersect(userBGoals!.Select(g => g.Id)));
    }

    [Fact]
    public async Task GetForUser_PreservesEmojiAndNullIcons()
    {
        // Arrange
        const string userId = "62a29c15f4605c4c9fa7f306";
        var goals = new List<Goal>
        {
            new() { Id = "62a3f587102e921da1253d32", Name = "House Down Payment", UserId = userId, Icon = "🤺" },
            new() { Id = "62a3f5e0102e921da1253d33", Name = "Emergency Fund", UserId = userId, Icon = null }
        };
        var controller = CreateController(goals);

        // Act
        var result = await controller.GetForUser(userId);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(2, result!.Count);
        Assert.Equal("🤺", result.Single(g => g.Id == "62a3f587102e921da1253d32").Icon);
        Assert.Null(result.Single(g => g.Id == "62a3f5e0102e921da1253d33").Icon);
    }

    private GoalController CreateController(List<Goal> goals)
    {
        var users = collections.GetUsers();
        IGoalsService goalsService = new FilteringFakeGoalsService(goals);
        IUsersService usersService = new FakeUsersService(users, users[0]);
        var controller = new GoalController(goalsService, usersService);
        controller.ControllerContext.HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        return controller;
    }

    private static List<Goal> CreateDeterministicGoals(string targetUserId, string otherUserId) =>
        new()
        {
            new()
            {
                Id = "62a3f587102e921da1253d32",
                Name = "House Down Payment",
                TargetAmount = 100000,
                Balance = 73501.82,
                UserId = targetUserId,
                Icon = "🏡"
            },
            new()
            {
                Id = "62a3f5e0102e921da1253d33",
                Name = "Tesla Model Y",
                TargetAmount = 60000,
                Balance = 43840.02,
                UserId = targetUserId,
                Icon = null
            },
            new()
            {
                Id = "62a3f62e102e921da1253d34",
                Name = "Trip to London",
                TargetAmount = 3500,
                Balance = 753.89,
                UserId = otherUserId,
                Icon = "🚗"
            }
        };

    // Local test double that honors the userId filter, keeping shared FakeGoalsService unchanged.
    private sealed class FilteringFakeGoalsService : IGoalsService
    {
        private readonly List<Goal> _goals;

        public FilteringFakeGoalsService(List<Goal> goals) => _goals = goals;

        public Task<List<Goal>> GetAsync() => Task.FromResult(_goals.ToList());

        public Task<List<Goal>?> GetForUserAsync(string id) =>
            Task.FromResult<List<Goal>?>(_goals.Where(g => g.UserId == id).ToList());

        public Task<Goal?> GetAsync(string id) =>
            Task.FromResult(_goals.FirstOrDefault(g => g.Id == id));

        public Task CreateAsync(Goal newGoal) => Task.CompletedTask;

        public Task UpdateAsync(string id, Goal updatedGoal) => Task.CompletedTask;

        public Task RemoveAsync(string id) => Task.CompletedTask;
    }
}