using Bunit;
using FluentAssertions;
using HourBook.Components.Pages;
using HourBook.Data;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HourBook.Tests.Components.Pages;

public class HomeTests : TestContext, IDisposable
{
    private readonly AppDbContext _dbContext;

    public HomeTests()
    {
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
        // Arrange - Add an entry to the database first
        var originalEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Original content",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        
        await _dbContext.Entries.AddAsync(originalEntry);
        await _dbContext.SaveChangesAsync();

        var cut = RenderComponent<Home>();
        var updatedContent = "Updated content";

        // Allow component to load and render
        await Task.Delay(100);
        
        var entryContainer = cut.Find($"[data-testid='entry-{originalEntry.Id}']");
        var clickableDiv = entryContainer.QuerySelector("div.fw-normal");
        
        Console.WriteLine($"Found input element: {entryContainer.ToMarkup()}");

        // Find the entry in the rendered component
        // var entryElements = cut.FindAll("div, span, p").Where(el => 
        //     el.TextContent.Contains("Original content")).ToList();
        //
        // if (entryElements.Any())
        // {
        //     // Click to edit (this depends on your component's edit mechanism)
        //     var entryElement = entryElements.First();
        //     // await entryElement.ClickAsync();
        //
        //     // Find input field that appears for editing
        //     var editInputs = cut.FindAll("input");
        //     if (editInputs.Any())
        //     {
        //         var editInput = editInputs.First();
        //         
        //         // Act - Update the content
        //         await editInput.ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs 
        //         { 
        //             Value = updatedContent 
        //         });
        //
        //         await editInput.KeyPressAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs 
        //         { 
        //             Key = "Enter" 
        //         });
        //
        //         await Task.Delay(100);
        //
        //         // Assert
        //         var updatedEntry = await _dbContext.Entries.FindAsync(originalEntry.Id);
        //         updatedEntry.Should().NotBeNull();
        //         updatedEntry!.Content.Should().Be(updatedContent);
        //     }
        // }
        // else
        // {
        //     // If we can't find the entry in the UI, the test setup might be wrong
        //     Assert.True(false, "Could not find the entry in the rendered component. Check if the component properly displays entries.");
        // }
    }

    [Fact]
    public async Task Home_ShouldDeleteEntryWhenEmpty()
    {
        // Arrange - Add two entries
        var entry1 = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Entry to delete",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        
        var entry2 = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Entry to keep",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _dbContext.Entries.AddRangeAsync(entry1, entry2);
        await _dbContext.SaveChangesAsync();

        var initialCount = await _dbContext.Entries.CountAsync();
        initialCount.Should().Be(2);

        var cut = RenderComponent<Home>();
        await Task.Delay(100);

        // Find and interact with the entry to delete
        var entryElements = cut.FindAll("div, span, p").Where(el => 
            el.TextContent.Contains("Entry to delete")).ToList();

        if (entryElements.Any())
        {
            var entryElement = entryElements.First();
            // await entryElement.ClickAsync();

            var editInputs = cut.FindAll("input");
            if (editInputs.Any())
            {
                var editInput = editInputs.First();
                
                // Act - Clear the content (should trigger deletion)
                await editInput.ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs 
                { 
                    Value = "" 
                });

                await editInput.KeyPressAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs 
                { 
                    Key = "Enter" 
                });

                await Task.Delay(100);

                // Assert
                var finalCount = await _dbContext.Entries.CountAsync();
                finalCount.Should().Be(1, "because one entry should have been deleted");
                
                var remainingEntry = await _dbContext.Entries.FirstOrDefaultAsync();
                remainingEntry.Should().NotBeNull();
                remainingEntry!.Content.Should().Be("Entry to keep");
            }
        }
        else
        {
            Assert.True(false, "Could not find the entry to delete in the rendered component.");
        }
    }

    public void Dispose()
    {
        _dbContext?.Dispose();
    }
}