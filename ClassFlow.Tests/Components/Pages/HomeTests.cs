using Bunit;
using FluentAssertions;
using ClassFlow.Components.Pages;
using ClassFlow.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Xunit.Abstractions;
using ClassFlow.Infrastructure.Data;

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
        
        // Register configuration for EntryModal - Load from actual appsettings.json
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .Build();
        Services.AddSingleton<IConfiguration>(configuration);
        
        // Configure JSInterop for EntryModal - Mock all JS calls to return immediately
        JSInterop.Mode = JSRuntimeMode.Loose; // Allow any JS call without explicit setup
        JSInterop.SetupVoid("initialize");
        JSInterop.SetupVoid("addEscListener");
        JSInterop.SetupVoid("removeEscListener");
        JSInterop.SetupVoid("blurElement");
        JSInterop.SetupVoid("scrollSubjectIntoView");
        JSInterop.SetupVoid("console.log");
        
        // Ensure database is created
        _dbContext.Database.EnsureCreated();
    }

    [Fact]
    public void PageShouldRender()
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
    public async Task AddEntry()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var testContent = "test";

        // Act - Find input, type "test", and press Enter
        var input = cut.Find("input[data-testid='new-entry-input']");
        await input.InputAsync(new ChangeEventArgs { Value = testContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Assert - Check UI: entry appears as li element
        var listItem = cut.FindAll("li.list-group-item")
            .FirstOrDefault(li => li.InnerHtml.Contains(testContent));
        Assert.NotNull(listItem);
        Assert.Contains(testContent, listItem.InnerHtml);

        // Assert - Check Database: entry is persisted
        var entries = await _dbContext.Entries.ToListAsync();
        var entry = entries.FirstOrDefault(e => e.Content == testContent);
        Assert.NotNull(entry);
        Assert.Equal(testContent, entry.Content);
    }

    [Fact]
    public async Task EditEntry()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var originalContent = "Original Entry";
        var updatedContent = "Updated Entry";

        // Act - Add an entry using the input field
        var input = cut.Find("input[data-testid='new-entry-input']");
        await input.InputAsync(new ChangeEventArgs { Value = originalContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Get entry ID from database
        var entriesBeforeEdit = await _dbContext.Entries.ToListAsync();
        var entryBeforeEdit = entriesBeforeEdit.FirstOrDefault(e => e.Content == originalContent);
        Assert.NotNull(entryBeforeEdit);
        var now = entryBeforeEdit.UpdatedAt;

        // Find the entry using its ID and click on its text to edit
        var listItem = cut.Find($"li[data-testid=\"entry-{entryBeforeEdit.Id}\"]");
        var entryText = listItem.QuerySelector("span.entry-text");
        Assert.NotNull(entryText);
        await entryText.ClickAsync(new MouseEventArgs());

        // Wait a bit for the UI to update to edit mode
        await Task.Delay(100);

        // Edit the content and press Enter
        var editInput = listItem.QuerySelector("input");
        Assert.NotNull(editInput);
        await editInput.InputAsync(new ChangeEventArgs { Value = updatedContent });
        await editInput.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        // Assert - Check UI: updated content is displayed
        var updatedDiv = listItem.QuerySelector("div.fw-normal");
        Assert.NotNull(updatedDiv);
        Assert.Equal(updatedContent, updatedDiv.TextContent.Trim());

        // Assert - Check Database: entry is updated
        var entryFromDb = await _dbContext.Entries.FindAsync(entryBeforeEdit.Id);
        Assert.NotNull(entryFromDb);
        Assert.Equal(updatedContent, entryFromDb.Content);
        Assert.True(entryFromDb.UpdatedAt > now);
    }

    [Fact]
    public async Task OrderEntry()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var firstEntryContent = "First Entry";
        var secondEntryContent = "Second Entry";

        // Act - Add two entries
        var input = cut.Find("input[data-testid='new-entry-input']");
        
        // Add first entry
        await input.InputAsync(new ChangeEventArgs { Value = firstEntryContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });
        
        // Add second entry
        await input.InputAsync(new ChangeEventArgs { Value = secondEntryContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Assert - Get all list items (second entry should be first in the list)
        var listItems = cut.FindAll("li.list-group-item");
        Assert.Equal(2, listItems.Count);

        // Find the second entry (should be at the top)
        var secondEntryListItem = listItems.FirstOrDefault(li => li.InnerHtml.Contains(secondEntryContent));
        Assert.NotNull(secondEntryListItem);
        
        // Find the first entry (should be at the bottom)
        var firstEntryListItem = listItems.FirstOrDefault(li => li.InnerHtml.Contains(firstEntryContent));
        Assert.NotNull(firstEntryListItem);

        // Assert - Check that the second entry (top) has disabled up button
        var secondEntryUpButton = secondEntryListItem.QuerySelector("button.order-up");
        Assert.NotNull(secondEntryUpButton);
        Assert.True(secondEntryUpButton.HasAttribute("disabled"));

        // Assert - Check that the first entry (bottom) has disabled down button
        var firstEntryDownButton = firstEntryListItem.QuerySelector("button.order-down");
        Assert.NotNull(firstEntryDownButton);
        Assert.True(firstEntryDownButton.HasAttribute("disabled"));

        // Get initial database state
        var entriesBeforeMove = await _dbContext.Entries.ToListAsync();
        var firstEntryBeforeMove = entriesBeforeMove.FirstOrDefault(e => e.Content == firstEntryContent);
        var secondEntryBeforeMove = entriesBeforeMove.FirstOrDefault(e => e.Content == secondEntryContent);
        Assert.NotNull(firstEntryBeforeMove);
        Assert.NotNull(secondEntryBeforeMove);
        Assert.True(secondEntryBeforeMove.Order > firstEntryBeforeMove.Order);

        // Act - Press down button on the top entry (second entry)
        var secondEntryDownButton = secondEntryListItem.QuerySelector("button.order-down");
        Assert.NotNull(secondEntryDownButton);
        await secondEntryDownButton.ClickAsync(new MouseEventArgs());

        // Assert - Check UI: order should be changed
        var listItemsAfterMove = cut.FindAll("li.list-group-item");
        Assert.Equal(2, listItemsAfterMove.Count);
        
        // First entry should now be at the top
        Assert.Contains(firstEntryContent, listItemsAfterMove[0].InnerHtml);
        // Second entry should now be at the bottom
        Assert.Contains(secondEntryContent, listItemsAfterMove[1].InnerHtml);

        // Assert - Check Database: order should be changed
        var entriesAfterMove = await _dbContext.Entries.ToListAsync();
        var firstEntryAfterMove = entriesAfterMove.FirstOrDefault(e => e.Content == firstEntryContent);
        var secondEntryAfterMove = entriesAfterMove.FirstOrDefault(e => e.Content == secondEntryContent);
        Assert.NotNull(firstEntryAfterMove);
        Assert.NotNull(secondEntryAfterMove);
        Assert.True(firstEntryAfterMove.Order > secondEntryAfterMove.Order);

        // Act - Press up button on the bottom entry (second entry) to move it back to top
        var secondEntryListItemAfterMove = listItemsAfterMove.FirstOrDefault(li => li.InnerHtml.Contains(secondEntryContent));
        Assert.NotNull(secondEntryListItemAfterMove);
        secondEntryUpButton = secondEntryListItemAfterMove.QuerySelector("button.order-up");
        Assert.NotNull(secondEntryUpButton);
        await secondEntryUpButton.ClickAsync(new MouseEventArgs());

        // Assert - Check UI: order should be back to original
        var listItemsAfterSecondMove = cut.FindAll("li.list-group-item");
        Assert.Equal(2, listItemsAfterSecondMove.Count);
        
        // Second entry should now be back at the top
        Assert.Contains(secondEntryContent, listItemsAfterSecondMove[0].InnerHtml);
        // First entry should now be back at the bottom
        Assert.Contains(firstEntryContent, listItemsAfterSecondMove[1].InnerHtml);

        // Assert - Check Database: order should be back to original
        var entriesAfterSecondMove = await _dbContext.Entries.ToListAsync();
        var firstEntryAfterSecondMove = entriesAfterSecondMove.FirstOrDefault(e => e.Content == firstEntryContent);
        var secondEntryAfterSecondMove = entriesAfterSecondMove.FirstOrDefault(e => e.Content == secondEntryContent);
        Assert.NotNull(firstEntryAfterSecondMove);
        Assert.NotNull(secondEntryAfterSecondMove);
        Assert.True(secondEntryAfterSecondMove.Order > firstEntryAfterSecondMove.Order);
    }

    [Fact]
    public async Task EscapeEditEntry()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var originalContent = "Entry to Edit";

        // Act - Add an entry through the input field
        var input = cut.Find("input[data-testid='new-entry-input']");
        await input.InputAsync(new ChangeEventArgs { Value = originalContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Get entry ID from database
        var entriesBeforeEdit = await _dbContext.Entries.ToListAsync();
        var entryBeforeEdit = entriesBeforeEdit.FirstOrDefault(e => e.Content == originalContent);
        Assert.NotNull(entryBeforeEdit);

        // Find the entry using its ID and click on its text to edit
        var listItem = cut.Find($"li[data-testid=\"entry-{entryBeforeEdit.Id}\"]");
        var entryText = listItem.QuerySelector("span.entry-text");
        Assert.NotNull(entryText);
        await entryText.ClickAsync(new MouseEventArgs());

        // Wait a bit for the UI to update to edit mode
        await Task.Delay(100);

        // Assert - Verify we're in edit mode (input field should be present)
        var editInput = listItem.QuerySelector("input");
        Assert.NotNull(editInput);

        // Act - Try to edit it by changing the content, then press Escape
        await editInput.InputAsync(new ChangeEventArgs { Value = "Modified Content" });
        await editInput.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Escape" });

        // Assert - Check UI: entry should be back to li element (not input mode)
        var entryTextAfterEscape = listItem.QuerySelector("span.entry-text");
        Assert.NotNull(entryTextAfterEscape);
        
        // Assert - Check that the text didn't change (still original content)
        Assert.Equal(originalContent, entryTextAfterEscape.TextContent.Trim());

        // Assert - Check that input field is gone (no longer in edit mode)
        var editInputAfterEscape = listItem.QuerySelector("input");
        Assert.Null(editInputAfterEscape);

        // Assert - Check Database: entry content should remain unchanged
        var entryFromDb = await _dbContext.Entries.FindAsync(entryBeforeEdit.Id);
        Assert.NotNull(entryFromDb);
        Assert.Equal(originalContent, entryFromDb.Content);
    }

    [Fact]
    public async Task BlurEditEntry()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var originalContent = "Entry to Edit";
        var updatedContent = "Updated via Blur";

        // Act - Add an entry through the input field
        var input = cut.Find("input[data-testid='new-entry-input']");
        await input.InputAsync(new ChangeEventArgs { Value = originalContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Get entry ID from database
        var entriesBeforeEdit = await _dbContext.Entries.ToListAsync();
        var entryBeforeEdit = entriesBeforeEdit.FirstOrDefault(e => e.Content == originalContent);
        Assert.NotNull(entryBeforeEdit);
        var now = entryBeforeEdit.UpdatedAt;

        // Find the entry using its ID and click on its text to edit
        var listItem = cut.Find($"li[data-testid=\"entry-{entryBeforeEdit.Id}\"]");
        var entryText = listItem.QuerySelector("span.entry-text");
        Assert.NotNull(entryText);
        await entryText.ClickAsync(new MouseEventArgs());

        // Wait a bit for the UI to update to edit mode
        await Task.Delay(100);

        // Assert - Verify we're in edit mode (input field should be present)
        var editInput = listItem.QuerySelector("input");
        Assert.NotNull(editInput);

        // Act - Edit the content and trigger blur by clicking away
        await editInput.InputAsync(new ChangeEventArgs { Value = updatedContent });
        await editInput.TriggerEventAsync("onblur", new FocusEventArgs());

        // Assert - Check UI: entry should be back to li element (not input mode)
        var entryTextAfterBlur = listItem.QuerySelector("span.entry-text");
        Assert.NotNull(entryTextAfterBlur);
        
        // Assert - Check that the text has changed to the updated content
        Assert.Equal(updatedContent, entryTextAfterBlur.TextContent.Trim());

        // Assert - Check that input field is gone (no longer in edit mode)
        var editInputAfterBlur = listItem.QuerySelector("input");
        Assert.Null(editInputAfterBlur);

        // Assert - Check Database: entry content should be updated
        var entryFromDb = await _dbContext.Entries.FindAsync(entryBeforeEdit.Id);
        Assert.NotNull(entryFromDb);
        Assert.Equal(updatedContent, entryFromDb.Content);
        Assert.True(entryFromDb.UpdatedAt > now);
    }

    [Fact]
    public async Task DeleteEntry()
    {
        // Arrange
        var cut = RenderComponent<Home>();
        var entryContent = "Entry to Delete";

        // Act - Add an entry
        var input = cut.Find("input[data-testid='new-entry-input']");
        await input.InputAsync(new ChangeEventArgs { Value = entryContent });
        await input.KeyUpAsync(new KeyboardEventArgs { Key = "Enter" });

        // Get entry ID from database
        var entriesBeforeDelete = await _dbContext.Entries.ToListAsync();
        var entryBeforeDelete = entriesBeforeDelete.FirstOrDefault(e => e.Content == entryContent);
        Assert.NotNull(entryBeforeDelete);

        // Find the entry using its ID
        var listItem = cut.Find($"li[data-testid=\"entry-{entryBeforeDelete.Id}\"]");
        Assert.NotNull(listItem);

        // Act - Click on the entry text to edit it
        var entryText = listItem.QuerySelector("span.entry-text");
        Assert.NotNull(entryText);
        await entryText.ClickAsync(new MouseEventArgs());

        // Wait a bit for the UI to update to edit mode
        await Task.Delay(100);

        // Clear all characters and press Enter
        var editInput = listItem.QuerySelector("input");
        Assert.NotNull(editInput);
        await editInput.InputAsync(new ChangeEventArgs { Value = string.Empty });
        await editInput.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        // Assert - Check UI: entry should be deleted
        var listItemsAfterDelete = cut.FindAll("li.list-group-item");
        var deletedEntry = listItemsAfterDelete.FirstOrDefault(li => li.InnerHtml.Contains(entryContent));
        Assert.Null(deletedEntry);

        // Assert - Check Database: entry should be deleted
        var entriesAfterDelete = await _dbContext.Entries.ToListAsync();
        var entryAfterDelete = entriesAfterDelete.FirstOrDefault(e => e.Content == entryContent);
        Assert.Null(entryAfterDelete);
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
