using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using FluentAssertions;
using ClassFlow.Components.Pages;
using ClassFlow.Data;
using ClassFlow.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;
using ClassFlow;

namespace ClassFlow.ClassFlow.Tests.Components.Pages;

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
        Services.AddScoped<ApiService, FakeApiService>();
        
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
        titleElement.Should().NotBeNull("because the page should have a title containing 'ClassFlow'");
        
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

    [Fact]
    public async Task NewEntriesAreCreatedWithIncreasingOrder()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testEntry_1 = "Test Entry 1";
        var testEntry_2_ = "Test Entry 2";

        // Act - Add Test Entry 1
        var input = cut.Find("input[data-testid=\"new-entry-input\"]");
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_1 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Act - Add Test Entry 2
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_2_ });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Assert
        var entries = await _dbContext.Entries.ToListAsync();
        var testEntry_1FromDb = entries.FirstOrDefault(e => e.Content == testEntry_1);
        var testEntry_2_FromDb = entries.FirstOrDefault(e => e.Content == testEntry_2_);

        Assert.NotNull(testEntry_1FromDb);
        Assert.NotNull(testEntry_2_FromDb);
        Assert.True(testEntry_2_FromDb.Order > testEntry_1FromDb.Order, 
            "Test Entry 2 should have a greater order than the Test Entry 1");
    }

    [Fact]
    public async Task NewEntriesAppearInCorrectOrderInUi()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testEntry_1 = "Test Entry 1";
        var testEntry_2_ = "Test Entry 2";

        // Act - Add Test Entry 1
        var input = cut.Find("input[data-testid=\"new-entry-input\"]");
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_1 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Act - Add Test Entry 2
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_2_ });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Assert
        var listItems = cut.FindAll("li.list-group-item");
        Assert.Equal(2, listItems.Count);

        // Test Entry 2 should be first in the list (top)
        Assert.Contains(testEntry_2_, listItems[0].InnerHtml);
        // Test Entry 1 should be second in the list (bottom)
        Assert.Contains(testEntry_1, listItems[1].InnerHtml);
    }
    
    [Fact]
    public async Task MovingEntryUpUpdatesOrderInDatabase()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testEntry_1 = "Test Entry 1";
        var testEntry_2 = "Test Entry 2";

        // Add two entries
        var input = cut.Find("input[data-testid=\"new-entry-input\"]");
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_1 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_2 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Get the entries from database to verify initial state
        var entries = await _dbContext.Entries.ToListAsync();
        var testEntry_1_FromDb = entries.First(e => e.Content == testEntry_1);
        var testEntry_2_FromDb = entries.First(e => e.Content == testEntry_2);
        var initialFirstOrder = testEntry_1_FromDb.Order;
        var initialSecondOrder = testEntry_2_FromDb.Order;

        // Act - Click the up button on the Test Entry 2
        var upButton = cut.Find($"li[data-testid=\"entry-{testEntry_1_FromDb.Id}\"] .order-up");
        await upButton.ClickAsync(new MouseEventArgs());

        // Assert
        entries = await _dbContext.Entries.ToListAsync();
        testEntry_1_FromDb = entries.First(e => e.Content == testEntry_1);
        testEntry_2_FromDb = entries.First(e => e.Content == testEntry_2);

        Assert.True(testEntry_1_FromDb.Order > initialFirstOrder, "Test Entry 1's order should increase");
        Assert.True(testEntry_2_FromDb.Order < initialSecondOrder, "Test Entry 2's order should decrease");
        Assert.True(testEntry_1_FromDb.Order > testEntry_2_FromDb.Order, "Test Entry 1 should now have higher order than Test Entry 2");
    }

    [Fact]
    public async Task MovingEntryDownUpdatesOrderInDatabase()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testEntry_1 = "Test Entry 1";
        var testEntry_2 = "Test Entry 2";

        // Add two entries
        var input = cut.Find("input[data-testid=\"new-entry-input\"]");
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_1 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_2 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Get the entries from database to verify initial state
        var entries = await _dbContext.Entries.ToListAsync();
        var testEntry_1_FromDb = entries.First(e => e.Content == testEntry_1);
        var testEntry_2_FromDb = entries.First(e => e.Content == testEntry_2);
        var initialFirstOrder = testEntry_1_FromDb.Order;
        var initialSecondOrder = testEntry_2_FromDb.Order;

        // Act - Click the down button on the Test Entry 1
        var downButton = cut.Find($"li[data-testid=\"entry-{testEntry_2_FromDb.Id}\"] .order-down");
        await downButton.ClickAsync(new MouseEventArgs());

        // Assert
        entries = await _dbContext.Entries.ToListAsync();
        testEntry_1_FromDb = entries.First(e => e.Content == testEntry_1);
        testEntry_2_FromDb = entries.First(e => e.Content == testEntry_2);

        Assert.True(testEntry_1_FromDb.Order > initialFirstOrder, "Test Entry 1's order should increase");
        Assert.True(testEntry_2_FromDb.Order < initialSecondOrder, "Test Entry 2's order should decrease");
        Assert.True(testEntry_1_FromDb.Order > testEntry_2_FromDb.Order, "Test Entry 1 should now have higher order than Test Entry 2");
    }
    
    [Fact]
    public async Task MovingEntryUpUpdatesOrderInUi()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testEntry_1 = "Test Entry 1";
        var testEntry_2 = "Test Entry 2";

        // Add two entries
        var input = cut.Find("input[data-testid=\"new-entry-input\"]");
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_1 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_2 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Get initial UI state
        var listItems = cut.FindAll("li.list-group-item");
        Assert.Equal(2, listItems.Count);
        Assert.Contains(testEntry_2, listItems[0].InnerHtml); // First entry should be at top
        Assert.Contains(testEntry_1, listItems[1].InnerHtml); // Second entry should be at bottom

        // Act - Click the up button on the second entry
        var upButton = listItems[1].QuerySelector(".order-up");
        Assert.NotNull(upButton);
        await upButton.ClickAsync(new MouseEventArgs());

        // Assert - Verify UI order has changed
        listItems = cut.FindAll("li.list-group-item");
        Assert.Equal(2, listItems.Count);
        Assert.Contains(testEntry_1, listItems[0].InnerHtml); // First entry should now be at top
        Assert.Contains(testEntry_2, listItems[1].InnerHtml); // Second entry should now be at bottom
    }

    [Fact]
    public async Task MovingEntryDownUpdatesOrderInUi()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testEntry_1 = "Test Entry 1";
        var testEntry_2 = "Test Entry 2";

        // Add two entries
        var input = cut.Find("input[data-testid=\"new-entry-input\"]");
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_1 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });
        await input.InputAsync(new ChangeEventArgs { Value = testEntry_2 });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Get initial UI state
        var listItems = cut.FindAll("li.list-group-item");
        Assert.Equal(2, listItems.Count);
        Assert.Contains(testEntry_2, listItems[0].InnerHtml); // First entry should be at top
        Assert.Contains(testEntry_1, listItems[1].InnerHtml); // Second entry should be at bottom

        // Act - Click the down button on the first entry
        var downButton = listItems[0].QuerySelector(".order-down");
        Assert.NotNull(downButton);
        await downButton.ClickAsync(new MouseEventArgs());

        // Assert - Verify UI order has changed
        listItems = cut.FindAll("li.list-group-item");
        Assert.Equal(2, listItems.Count);
        Assert.Contains(testEntry_1, listItems[0].InnerHtml); // First entry should now be at top
        Assert.Contains(testEntry_2, listItems[1].InnerHtml); // Second entry should now be at bottom
    }

    public new void Dispose()
    {
        _dbContext?.Dispose();
    }
}

public class FakeApiService : ApiService
{
    public FakeApiService() : base(new FakeHttpClientFactory()) { }
    public override Task<string?> UploadFileAsync(byte[] fileBytes, string fileName)
        => Task.FromResult<string?>("/uploads/fake-url.png");
}

public class FakeHttpClientFactory : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new HttpClient();
}