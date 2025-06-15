using Bunit;
using FluentAssertions;
using HourBook.Components.Pages;
using HourBook.Data;
using HourBook.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace HourBook.HourBook.Tests.Components.Pages;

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
    public void PageShouldRenderCorrectly()
    {
        // Arrange & Act
        var cut = RenderComponent<Home>();

        // Assert - Check if component renders without errors
        cut.Should().NotBeNull();
        
        var titleElement = cut.Find("h1");
        titleElement.Should().NotBeNull("because the page should have a title containing 'HourBook'");
        
        var input = cut.Find("input[data-testid='new-entry-input']");
        input.Should().NotBeNull("because the input field is required for adding new entries");
    }
    
    [Fact]
    public async Task TypingAndPressingEnterAddsEntryToUi()
    {
        // Arrange
        var cut = RenderComponent<Home>();

        // Act
        var input = cut.Find("input[data-testid=\"new-entry-input\"]");
        var testContent = "Test Entry";

        await input.InputAsync(new ChangeEventArgs { Value = testContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Assert
        var listItem = cut.FindAll("li.list-group-item")
            .FirstOrDefault(li => li.InnerHtml.Contains(testContent));
    
        Assert.NotNull(listItem);
        Assert.Contains(testContent, listItem.InnerHtml);

        // Also assert that input is cleared
        Assert.Equal(string.Empty, input.GetAttribute("value"));
    }
    
    [Fact]
    public async Task AddNewEntryPersistsToDatabase()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testContent = "Database Entry";

        // Act
        var input = cut.Find("input[data-testid=\"new-entry-input\"]");
        await input.InputAsync(new ChangeEventArgs { Value = testContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Assert (DB level)
        var entries = await _dbContext.Entries.ToListAsync();
        var entry = entries.FirstOrDefault(e => e.Content == testContent);

        Assert.NotNull(entry);
        Assert.Equal(testContent, entry.Content);
        Assert.True(entry.CreatedAt <= DateTime.UtcNow);
        Assert.True(entry.UpdatedAt <= DateTime.UtcNow);
    }

    
    [Fact]
    public async Task ClickingOnEntrySwitchesToEditMode()
    {
        // Arrange
        var testContent = "Editable Entry";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        // Pre-populate DB
        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = testContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        // Act
        var cut = RenderComponent<Home>();

        // Wait for entries to load
        await Task.Delay(100); // optional depending on timing

        // Find the entry display div
        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Find the clickable div inside the entry and click it
        var clickableDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(clickableDiv);

        await clickableDiv.ClickAsync(new MouseEventArgs());

        // Assert: the input should now be visible inside the same list item
        var editInput = listItem.QuerySelector("input");
        Assert.NotNull(editInput);
        Assert.Equal(testContent, editInput.GetAttribute("value"));
    }
    
    [Fact]
    public async Task EditingEntryAndPressingEnterUpdatesUi()
    {
        // Arrange
        var originalContent = "Original Entry";
        var updatedContent = "Updated Entry";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        // Find the entry list item
        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Click to enter edit mode
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Find the input and simulate user typing
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);

        await input.InputAsync(new ChangeEventArgs { Value = updatedContent });
        await input.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        // Assert: input is gone, new content is shown
        var updatedDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(updatedDiv);
        Assert.Equal(updatedContent, updatedDiv.TextContent.Trim());
    }
    
    [Fact]
    public async Task PressingEscapeCancelsEditAndRestoresOriginalContentInUi()
    {
        // Arrange
        var originalContent = "Original Entry";
        var attemptedUpdate = "Attempted Update";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Click to edit
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Edit the content
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);

        await input.InputAsync(new ChangeEventArgs { Value = attemptedUpdate });
        await input.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Escape" });

        // Assert: input is gone, original content is visible again
        var div = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(div);
        Assert.Equal(originalContent, div.TextContent.Trim());
    }
    
    [Fact]
    public async Task EditingEntryAndBlurringUpdatesUi()
    {
        // Arrange
        var originalContent = "Original Entry";
        var updatedContent = "Updated via Blur";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Enter edit mode
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Change value
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);
        await input.InputAsync(new ChangeEventArgs { Value = updatedContent });

        // Trigger blur (simulating user clicking away)
        await input.TriggerEventAsync("onblur", new FocusEventArgs());

        // Assert: input has disappeared and content div has updated content
        var newContentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(newContentDiv);
        Assert.Equal(updatedContent, newContentDiv.TextContent.Trim());
    }
    
    [Fact]
    public async Task EditingEntryAndPressingEnterUpdatesDatabase()
    {
        // Arrange
        var originalContent = "Original Entry";
        var updatedContent = "Updated Entry";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Enter edit mode
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Change value and press Enter
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);
        await input.InputAsync(new ChangeEventArgs { Value = updatedContent });
        await input.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        // Act: reload the entry from the database
        var entryFromDb = await _dbContext.Entries.FindAsync(entryId);

        // Assert
        Assert.NotNull(entryFromDb);
        Assert.Equal(updatedContent, entryFromDb.Content);
        Assert.True(entryFromDb.UpdatedAt > now); // Make sure UpdatedAt was modified
    }

    [Fact]
    public async Task EditingEntryAndBlurringPersistsChangeToDatabase()
    {
        // Arrange
        var originalContent = "Original Entry";
        var updatedContent = "Updated via Blur";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Enter edit mode
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Change value
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);
        await input.InputAsync(new ChangeEventArgs { Value = updatedContent });

        // Simulate blur event (user clicks away)
        await input.TriggerEventAsync("onblur", new FocusEventArgs());

        // Assert: check database for updated content
        var entryFromDb = await _dbContext.Entries.FindAsync(entryId);
        Assert.NotNull(entryFromDb);
        Assert.Equal(updatedContent, entryFromDb.Content);
        Assert.True(entryFromDb.UpdatedAt > now);
    }

    [Fact]
    public async Task EditingEntryToEmptyStringAndPressingEnterDeletesEntryFromUi()
    {
        // Arrange
        var originalContent = "Entry To Delete";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Enter edit mode
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Empty the input
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);
        await input.InputAsync(new ChangeEventArgs { Value = string.Empty });
        
        // Press Enter
        await input.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        // Assert: the li should no longer be present in the UI
        var liElements = cut.FindAll($"li[data-testid=\"entry-{entryId}\"]");
        Assert.Empty(liElements);
    }
    
    [Fact]
    public async Task EditingEntryToEmptyStringAndBlurringDeletesEntryFromUi()
    {
        // Arrange
        var originalContent = "Entry To Delete";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Enter edit mode
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Empty the input
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);
        await input.InputAsync(new ChangeEventArgs { Value = string.Empty });

        // Simulate blur (click away)
        await input.TriggerEventAsync("onblur", new FocusEventArgs());

        // Assert: the li should no longer be present in the UI
        var liElements = cut.FindAll($"li[data-testid=\"entry-{entryId}\"]");
        Assert.Empty(liElements);
    }
    
    [Fact]
    public async Task EditingEntryToEmptyStringAndPressingEnterDeletesEntryFromDatabase()
    {
        // Arrange
        var originalContent = "Entry To Delete";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Enter edit mode
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Clear input content
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);
        await input.InputAsync(new ChangeEventArgs { Value = string.Empty });

        // Simulate pressing Enter key
        await input.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        // Assert: Entry no longer exists in database
        var entryFromDb = await _dbContext.Entries.FindAsync(entryId);
        Assert.Null(entryFromDb);
    }

    [Fact]
    public async Task EditingEntryToEmptyStringAndBlurringDeletesEntryFromDatabase()
    {
        // Arrange
        var originalContent = "Entry To Delete";
        var now = DateTime.UtcNow;
        var entryId = Guid.NewGuid();

        _dbContext.Entries.Add(new Entry
        {
            Id = entryId,
            Content = originalContent,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        var listItem = cut.Find($"li[data-testid=\"entry-{entryId}\"]");

        // Enter edit mode
        var contentDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(contentDiv);
        await contentDiv.ClickAsync(new MouseEventArgs());

        // Clear input content
        var input = listItem.QuerySelector("input");
        Assert.NotNull(input);
        await input.InputAsync(new ChangeEventArgs { Value = string.Empty });

        // Trigger blur to save changes (and delete)
        await input.TriggerEventAsync("onblur", new FocusEventArgs());

        // Assert: Entry no longer exists in database
        var entryFromDb = await _dbContext.Entries.FindAsync(entryId);
        Assert.Null(entryFromDb);
    }

    public new void Dispose()
    {
        _dbContext?.Dispose();
    }
}