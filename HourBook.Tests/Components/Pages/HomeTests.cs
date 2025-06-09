using Bunit;
using FluentAssertions;
using HourBook;
using HourBook.Components.Pages;
using HourBook.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HourBook.Tests.Components.Pages;

public class HomeTests : TestContext
{
    private readonly AppDbContext _context;

    public HomeTests()
    {
        // Setup in-memory database
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: "TestDb")
            .Options;
        _context = new AppDbContext(options);
        
        // Register services
        Services.AddSingleton(_context);
    }

    [Fact]
    public void Home_ShouldRenderCorrectly()
    {
        // Arrange
        var cut = RenderComponent<Home>();

        // Assert
        cut.Find("h1").TextContent.Should().Be("HourBook");
        cut.Find("input[placeholder='Type and press Enter to add']").Should().NotBeNull();
    }

    [Fact]
    public async Task Home_ShouldCancelEditOnEscape()
    {
        // Arrange
        var entry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Original content",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _context.Entries.Add(entry);
        await _context.SaveChangesAsync();

        var cut = RenderComponent<Home>();

        // Act
        cut.Find("div.fw-normal").Click();
        var editInput = cut.Find("input.form-control");
        editInput.Input("This should not be saved");
        editInput.KeyUp("Escape");

        // Assert
        var updatedEntry = await _context.Entries.FindAsync(entry.Id);
        updatedEntry.Should().NotBeNull();
        updatedEntry!.Content.Should().Be("Original content");
    }
} 