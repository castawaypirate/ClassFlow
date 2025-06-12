using Bunit;
using FluentAssertions;
using HourBook.Components.Pages;
using HourBook.Data;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace HourBook.Tests.Components.Pages;

public class HomeTests : TestContext, IDisposable
{
    private readonly ITestOutputHelper _testOutputHelper;
    private readonly AppDbContext _dbContext;

    public HomeTests(ITestOutputHelper testOutputHelper)
    {
        _testOutputHelper = testOutputHelper;
        // Create a unique database name for each test instance
        var databaseName = $"TestDb_{Guid.NewGuid()}";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: databaseName)
            .Options;
        
        _dbContext = new AppDbContext(options);

        // Register services - register as scoped to match typical DI patterns
        Services.AddScoped<AppDbContext>(_ => _dbContext);
        
        // Ensure database is created
        _dbContext.Database.EnsureCreated();
    }

    [Fact]
    public void Home_ShouldRenderCorrectly()
    {
        // Arrange & Act
        var cut = RenderComponent<Home>();

        // Assert - Check if component renders without errors
        cut.Should().NotBeNull();
        
        var titleElement = cut.Find("h1");
        titleElement.Should().NotBeNull("because the page should have a title containing 'HourBook'");
    }

    [Fact]
    public void Home_ShouldHaveInputField()
    {
        // Arrange & Act
        var cut = RenderComponent<Home>();

        var input = cut.Find("input[data-testid='new-entry-input']");
        input.Should().NotBeNull("because the input field is required for adding new entries");
    }

    [Fact]
    public async Task Home_ShouldAddNewEntry()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testContent = "Test entry";

        // Find the input field using ID
        var input = cut.Find("input[data-testid='new-entry-input']");
        input.Should().NotBeNull("because the input field is required for adding new entries");
        
        // Act - Simulate user input
        input.Input("Test entry");
        await input.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });
        
        // Allow time for async operations
        await Task.Delay(100);
        
        // Assert
        var entries = await _dbContext.Entries.ToListAsync();
        var entry = entries.FirstOrDefault(e => e.Content == testContent);
        entry.Should().NotBeNull($"because an entry with content '{testContent}' should have been added");
        entry!.Content.Should().Be(testContent);
    }

    [Fact]
    public async Task Home_ShouldEditEntry()
    {
        // Arrange - Add entry
        var entry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _dbContext.Entries.AddRangeAsync(entry);
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();
        await Task.Delay(100);

        // Act - Click entry
        var entryContainer = cut.Find($"[data-testid='entry-{entry.Id}']");
        var entryDiv = entryContainer.QuerySelector("div.fw-normal");
        entryDiv.Click();
        cut.Render();

        // Act - Simulate user input
        var entryInput = entryContainer.QuerySelector("input");
        await entryInput.InputAsync(new ChangeEventArgs { Value = "Updated test entry" });
        await entryInput.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        await Task.Delay(100);
        
        // Find the li element using ID
        entryContainer = cut.Find($"[data-testid='entry-{entry.Id}']");
        var updatedEntryDiv = entryContainer.QuerySelector("div.fw-normal");

        // Assert UI
        Assert.NotNull(updatedEntryDiv);
        Assert.Equal("Updated test entry", updatedEntryDiv.TextContent);

        // Assert Database
        var updatedEntry = await _dbContext.Entries.FindAsync(entry.Id);
        Assert.Equal("Updated test entry", updatedEntry?.Content);
    }


    [Fact]
    public async Task Home_ShouldDeleteEntry()
    {
        // Arrange - Add entry
        var entry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _dbContext.Entries.AddAsync(entry);
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();
        await Task.Delay(100);

        // Act - Click entry
        var entryContainer = cut.Find($"[data-testid='entry-{entry.Id}']");
        var entryDiv = entryContainer.QuerySelector("div.fw-normal");
        entryDiv.Click();
        cut.Render();
        
        // Act - Simulate user input
        var entryInput = entryContainer.QuerySelector("input");
        await entryInput.InputAsync(new ChangeEventArgs { Value = "" });
        await entryInput.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        await Task.Delay(100);
        
        // Find the li element using ID
        var deletedElements = cut.FindAll($"[data-testid='entry-{entry.Id}']");
        
        // Assert UI
        Assert.Empty(deletedElements);

        // Assert Database
        var updatedEntry = await _dbContext.Entries.FindAsync(entry.Id);
        Assert.Null(updatedEntry);
    }

    public void Dispose()
    {
        _dbContext?.Dispose();
    }
}