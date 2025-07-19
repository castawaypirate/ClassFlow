using Bunit;
using FluentAssertions;
using ClassFlow.Components;
using ClassFlow.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;
using ClassFlow.Infrastructure.Data;

namespace ClassFlow.ClassFlow.Tests.Components;

public class EntryModalTests : TestContext, IDisposable
{
    private readonly ITestOutputHelper _testOutputHelper;
    private readonly AppDbContext _dbContext;

    public EntryModalTests(ITestOutputHelper testOutputHelper)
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
        
        // Configure JSInterop for EntryModal
        JSInterop.SetupVoid("initialize", _ => true);
        JSInterop.SetupVoid("addEscListener", _ => true);
        JSInterop.SetupVoid("removeEscListener", _ => true);
        JSInterop.SetupVoid("blurElement", _ => true);
        JSInterop.SetupVoid("scrollSubjectIntoView", _ => true);
        
        // Ensure database is created
        _dbContext.Database.EnsureCreated();
    }

    [Fact]
    public void ModalShouldRender()
    {
        // Arrange - Create a test entry
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Act - Render the EntryModal component with IsVisible=true
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Assert - Check if component renders without errors
        cut.Should().NotBeNull();
        
        // Check for modal overlay
        var modalOverlay = cut.Find("div.modal-overlay");
        modalOverlay.Should().NotBeNull("because the modal overlay should be present when visible");
        
        // Check for modal content
        var modalContent = cut.Find("div.modal-content");
        modalContent.Should().NotBeNull("because the modal content should be present");
        
        // Check for modal title containing the entry content
        var modalTitle = cut.Find("h5.modal-title");
        modalTitle.Should().NotBeNull("because the modal should have a title");
        Assert.Equal(testEntry.Content, modalTitle.TextContent.Trim());
        
        // Check for close button
        var closeButton = cut.Find("button.esc-close-btn");
        closeButton.Should().NotBeNull("because the modal should have a close button");
    }

    [Fact]
    public async Task AddSubject()
    {
        // Arrange - Create a test entry with no subjects
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
            Subjects = new List<string>()
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        var testSubject = "C exercises";

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup
        await Task.Delay(100);

        // Assert - Initially should show the dashed placeholder (no subjects)
        var dashedPlaceholder = cut.Find("div.subject-gray-dash");
        Assert.NotNull(dashedPlaceholder);

        // Act - Find subjects label container and add button
        var subjectsLabelContainer = cut.Find("div.subjects-label-container");
        Assert.NotNull(subjectsLabelContainer);

        // Note: The add button is hidden by CSS (:hover pseudo-class) but since bUnit
        // doesn't handle CSS hover states and there's no C# event handler for onmouseover,
        // we directly access the button. In real usage, the user would hover to reveal it.
        var addSubjectButton = subjectsLabelContainer.QuerySelector("button.add-subject-btn");
        Assert.NotNull(addSubjectButton);

        // Click the add subject button to open dialog
        await addSubjectButton.ClickAsync(new MouseEventArgs());

        // Assert - Add subject dialog should be visible
        var addSubjectDialog = cut.Find("div.input-dialog-overlay");
        Assert.NotNull(addSubjectDialog);
        Assert.True(addSubjectDialog.ClassList.Contains("visible"));

        // Act - Enter subject name and press Enter
        var subjectInput = addSubjectDialog.QuerySelector("input.form-control");
        Assert.NotNull(subjectInput);
        await subjectInput.InputAsync(new ChangeEventArgs { Value = testSubject });
        await subjectInput.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        // Wait for database save and UI update
        await Task.Delay(200);

        // Assert - Check UI: dashed placeholder should be gone
        var dashedPlaceholderAfter = cut.FindAll("div.subject-gray-dash");
        Assert.Empty(dashedPlaceholderAfter);

        // Assert - Check UI: subject should appear as solid element
        var subjectElements = cut.FindAll("div.subject-solid");
        Assert.Single(subjectElements);
        Assert.Contains(testSubject, subjectElements[0].TextContent);

        // Assert - Check Database: subject should be persisted
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.NotNull(entryFromDb.Subjects);
        Assert.Single(entryFromDb.Subjects);
        Assert.Equal(testSubject, entryFromDb.Subjects[0]);

        // Assert - Dialog should be closed
        Assert.False(addSubjectDialog.ClassList.Contains("visible"));
    }

    [Fact]
    public void ModalTitleMatchesEntryContent()
    {
        // Arrange - Create a test entry with specific content directly in database
        var entryContent = "Advanced Physics Lesson";
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = entryContent,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1
        };

        // Add entry directly to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Act - Render the EntryModal component with the entry
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Assert - Check that modal title matches entry content exactly
        var modalTitle = cut.Find("h5.modal-title");
        Assert.NotNull(modalTitle);
        Assert.Equal(entryContent, modalTitle.TextContent.Trim());

        // Assert - Verify modal is visible
        var modalOverlay = cut.Find("div.modal-overlay");
        Assert.NotNull(modalOverlay);
        
        // Assert - Verify modal content is present
        var modalContent = cut.Find("div.modal-content");
        Assert.NotNull(modalContent);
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
