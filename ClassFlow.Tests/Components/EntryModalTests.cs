using Bunit;
using FluentAssertions;
using ClassFlow.Components;
using ClassFlow.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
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
    public void ModalTitleMatchesEntryContent()
    {
        // Arrange - Create a test entry with specific content directly in database
        var entryContent = "Test Entry";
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

        var testSubject = "Test Subject";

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
    public async Task EscapeAddSubject()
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

        var testSubject = "Test Subject";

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

        var addSubjectButton = subjectsLabelContainer.QuerySelector("button.add-subject-btn");
        Assert.NotNull(addSubjectButton);

        // Click the add subject button to open dialog
        await addSubjectButton.ClickAsync(new MouseEventArgs());

        // Assert - Add subject dialog should be visible
        var addSubjectDialog = cut.Find("div.input-dialog-overlay");
        Assert.NotNull(addSubjectDialog);
        Assert.True(addSubjectDialog.ClassList.Contains("visible"));

        // Act - Enter subject name in input and press Escape
        var subjectInput = addSubjectDialog.QuerySelector("input.form-control");
        Assert.NotNull(subjectInput);
        await subjectInput.InputAsync(new ChangeEventArgs { Value = testSubject });
        await subjectInput.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Escape" });

        // Wait for UI update
        await Task.Delay(200);

        // Assert - Check UI: dashed placeholder should still be present (no subjects added)
        var dashedPlaceholderAfter = cut.FindAll("div.subject-gray-dash");
        Assert.Single(dashedPlaceholderAfter);

        // Assert - Check UI: no subject elements should be present
        var subjectElements = cut.FindAll("div.subject-solid");
        Assert.Empty(subjectElements);

        // Assert - Check Database: no subjects should be persisted
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.NotNull(entryFromDb.Subjects);
        Assert.Empty(entryFromDb.Subjects);

        // Assert - Dialog should be closed
        Assert.False(addSubjectDialog.ClassList.Contains("visible"));

        // Assert - Main modal should still be open
        var modalOverlay = cut.Find("div.modal-overlay");
        Assert.NotNull(modalOverlay);
        var modalContent = cut.Find("div.modal-content");
        Assert.NotNull(modalContent);
    }

    [Fact]
    public async Task DeleteSubject()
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

        var testSubject = "Test Subject";

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup
        await Task.Delay(100);

        // Act - Add subject first (same as AddSubject test)
        var subjectsLabelContainer = cut.Find("div.subjects-label-container");
        Assert.NotNull(subjectsLabelContainer);

        var addSubjectButton = subjectsLabelContainer.QuerySelector("button.add-subject-btn");
        Assert.NotNull(addSubjectButton);

        // Click the add subject button to open dialog
        await addSubjectButton.ClickAsync(new MouseEventArgs());

        // Add subject
        var addSubjectDialog = cut.Find("div.input-dialog-overlay");
        var subjectInput = addSubjectDialog.QuerySelector("input.form-control");
        Assert.NotNull(subjectInput);
        await subjectInput.InputAsync(new ChangeEventArgs { Value = testSubject });
        await subjectInput.TriggerEventAsync("onkeydown", new KeyboardEventArgs { Key = "Enter" });

        // Wait for database save and UI update
        await Task.Delay(200);

        // Assert - Subject should be added
        var subjectElements = cut.FindAll("div.subject-solid");
        Assert.Single(subjectElements);
        Assert.Contains(testSubject, subjectElements[0].TextContent);

        // Act - Simulate right-click (context menu) to select the subject instead of regular click
        // This avoids the JS interop call that might be causing issues
        await subjectElements[0].TriggerEventAsync("oncontextmenu", new MouseEventArgs());

        // Wait for UI update
        await Task.Delay(100);

        // Assert - Re-query for subject elements after state change
        var updatedSubjectElements = cut.FindAll("div.subject-solid");
        Assert.Single(updatedSubjectElements);

        // Assert - Find the delete chip (x button) - should now be visible
        var deleteChip = updatedSubjectElements[0].QuerySelector("div.subject-delete-chip");
        Assert.NotNull(deleteChip);

        // Act - Click the delete chip (x button)
        await deleteChip.ClickAsync(new MouseEventArgs());

        // Wait for database save and UI update
        await Task.Delay(200);

        // Assert - Check UI: subject should be deleted, dashed placeholder should return
        var dashedPlaceholderAfter = cut.FindAll("div.subject-gray-dash");
        Assert.Single(dashedPlaceholderAfter);

        // Assert - Check UI: no subject elements should be present
        var subjectElementsAfterDelete = cut.FindAll("div.subject-solid");
        Assert.Empty(subjectElementsAfterDelete);

        // Assert - Check Database: subject should be deleted
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.NotNull(entryFromDb.Subjects);
        Assert.Empty(entryFromDb.Subjects);
    }

    [Fact]
    public async Task AddMinutes()
    {
        // Arrange - Create a test entry with no minutes
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
            Minutes = null
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        var testMinutes = 60;

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup
        await Task.Delay(100);

        // Act - Find minutes input field
        var minutesInput = cut.Find("input.minutes-input");
        Assert.NotNull(minutesInput);

        // Act - Enter minutes value and press Enter to save
        await minutesInput.InputAsync(new ChangeEventArgs { Value = testMinutes.ToString() });
        await minutesInput.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        // Wait for database save and UI update
        await Task.Delay(200);

        // Assert - Check UI: progress bar should show 50% (60 out of 120 max minutes)
        var progressBar = cut.Find("div.progress-bar");
        Assert.NotNull(progressBar);
        
        // Check the style attribute contains "width: 50%"
        var styleAttribute = progressBar.GetAttribute("style");
        Assert.Contains("width: 50%", styleAttribute);
        
        // Check the progress percentage text
        Assert.Equal("50%", progressBar.TextContent.Trim());

        // Assert - Check UI: minutes input should display the entered value
        Assert.Equal(testMinutes.ToString(), minutesInput.GetAttribute("value"));

        // Assert - Check Database: minutes should be persisted
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.Equal(testMinutes, entryFromDb.Minutes);
    }

    [Fact]
    public async Task RemoveMinutes()
    {
        // Arrange - Create a test entry with minutes already set
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
            Minutes = 60 // Start with 60 minutes
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup
        await Task.Delay(100);

        // Assert - Initially should show 60 minutes and 50% progress
        var minutesInput = cut.Find("input.minutes-input");
        Assert.NotNull(minutesInput);
        Assert.Equal("60", minutesInput.GetAttribute("value"));

        var progressBar = cut.Find("div.progress-bar");
        Assert.NotNull(progressBar);
        var initialStyleAttribute = progressBar.GetAttribute("style");
        Assert.Contains("width: 50%", initialStyleAttribute);
        Assert.Equal("50%", progressBar.TextContent.Trim());

        // Act - Clear the minutes input and press Enter
        await minutesInput.InputAsync(new ChangeEventArgs { Value = "" });
        await minutesInput.TriggerEventAsync("onkeyup", new KeyboardEventArgs { Key = "Enter" });

        // Wait for database save and UI update
        await Task.Delay(200);

        // Assert - Check UI: progress bar should show 0%
        var progressBarAfter = cut.Find("div.progress-bar");
        Assert.NotNull(progressBarAfter);
        
        // Check the style attribute contains "width: 0%"
        var styleAttributeAfter = progressBarAfter.GetAttribute("style");
        Assert.Contains("width: 0%", styleAttributeAfter);
        
        // Check the progress percentage text is 0%
        Assert.Equal("0%", progressBarAfter.TextContent.Trim());

        // Assert - Check UI: minutes input should be empty
        Assert.Equal("", minutesInput.GetAttribute("value"));

        // Assert - Check Database: minutes should be null (removed)
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.Null(entryFromDb.Minutes);
    }

    [Fact]
    public async Task MinutesInputValidation()
    {
        // Arrange - Create a test entry with no minutes
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
            Minutes = null
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup
        await Task.Delay(100);

        // Act - Find minutes input field
        var minutesInput = cut.Find("input.minutes-input");
        Assert.NotNull(minutesInput);

        // Act - Enter invalid text (not a number) and trigger blur to save
        await minutesInput.InputAsync(new ChangeEventArgs { Value = "abc" });
        await minutesInput.TriggerEventAsync("onblur", new FocusEventArgs());

        // Wait for validation and UI update
        await Task.Delay(100);

        // Assert - Check UI: minutes input should be cleared (validation clears invalid input)
        Assert.Equal("", minutesInput.GetAttribute("value"));

        // Assert - Check UI: progress bar should show 0%
        var progressBar = cut.Find("div.progress-bar");
        Assert.NotNull(progressBar);
        var styleAttribute = progressBar.GetAttribute("style");
        Assert.Contains("width: 0%", styleAttribute);
        Assert.Equal("0%", progressBar.TextContent.Trim());

        // Assert - Check Database: minutes should remain null (not saved)
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.Null(entryFromDb.Minutes);
    }

    [Fact]
    public async Task PaidCheckboxConfirmYes()
    {
        // Arrange - Create a test entry with paid = false
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
            IsPaid = false
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup
        await Task.Delay(100);

        // Assert - Initially checkbox should be unchecked
        var paidCheckbox = cut.Find("input#paidCheckbox");
        Assert.NotNull(paidCheckbox);
        Assert.False(paidCheckbox.HasAttribute("checked"));

        // Assert - Confirm dialog should not be visible initially
        var confirmDialog = cut.Find("div.confirm-dialog-overlay");
        Assert.NotNull(confirmDialog);
        Assert.False(confirmDialog.ClassList.Contains("visible"));

        // Act - Click the paid checkbox
        await paidCheckbox.ClickAsync(new MouseEventArgs());

        // Wait for UI update
        await Task.Delay(100);

        // Assert - Confirm dialog should now be visible
        var confirmDialogAfterClick = cut.Find("div.confirm-dialog-overlay");
        Assert.NotNull(confirmDialogAfterClick);
        Assert.True(confirmDialogAfterClick.ClassList.Contains("visible"));

        // Assert - Confirm dialog should show the "Are you sure" gif and buttons
        var sureButton = confirmDialogAfterClick.QuerySelector("button.sure-button");
        Assert.NotNull(sureButton);
        var noButton = confirmDialogAfterClick.QuerySelector("button:contains('no')");
        Assert.NotNull(noButton);

        // Act - Click "sure" button to confirm
        await sureButton.ClickAsync(new MouseEventArgs());

        // Wait for database save and UI update
        await Task.Delay(200);

        // Assert - Check UI: checkbox should now be checked
        var paidCheckboxAfter = cut.Find("input#paidCheckbox");
        Assert.NotNull(paidCheckboxAfter);
        Assert.True(paidCheckboxAfter.HasAttribute("checked"));

        // Assert - Check UI: confirm dialog should be hidden
        var confirmDialogAfterConfirm = cut.Find("div.confirm-dialog-overlay");
        Assert.NotNull(confirmDialogAfterConfirm);
        Assert.False(confirmDialogAfterConfirm.ClassList.Contains("visible"));

        // Assert - Check Database: IsPaid should be true
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.True(entryFromDb.IsPaid);
    }

    [Fact]
    public async Task PaidCheckboxConfirmNo()
    {
        // Arrange - Create a test entry with paid = false
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
            IsPaid = false
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup
        await Task.Delay(100);

        // Assert - Initially checkbox should be unchecked
        var paidCheckbox = cut.Find("input#paidCheckbox");
        Assert.NotNull(paidCheckbox);
        Assert.False(paidCheckbox.HasAttribute("checked"));

        // Assert - Confirm dialog should not be visible initially
        var confirmDialog = cut.Find("div.confirm-dialog-overlay");
        Assert.NotNull(confirmDialog);
        Assert.False(confirmDialog.ClassList.Contains("visible"));

        // Act - Click the paid checkbox
        await paidCheckbox.ClickAsync(new MouseEventArgs());

        // Wait for UI update
        await Task.Delay(100);

        // Assert - Confirm dialog should now be visible
        var confirmDialogAfterClick = cut.Find("div.confirm-dialog-overlay");
        Assert.NotNull(confirmDialogAfterClick);
        Assert.True(confirmDialogAfterClick.ClassList.Contains("visible"));

        // Assert - Confirm dialog should show the "Are you sure" gif and buttons
        var sureButton = confirmDialogAfterClick.QuerySelector("button.sure-button");
        Assert.NotNull(sureButton);
        var noButton = confirmDialogAfterClick.QuerySelector("button:contains('no')");
        Assert.NotNull(noButton);

        // Act - Click "no" button to cancel
        await noButton.ClickAsync(new MouseEventArgs());

        // Wait for UI update
        await Task.Delay(100);

        // Assert - Check UI: checkbox should remain unchecked
        var paidCheckboxAfter = cut.Find("input#paidCheckbox");
        Assert.NotNull(paidCheckboxAfter);
        Assert.False(paidCheckboxAfter.HasAttribute("checked"));

        // Assert - Check UI: confirm dialog should be hidden
        var confirmDialogAfterCancel = cut.Find("div.confirm-dialog-overlay");
        Assert.NotNull(confirmDialogAfterCancel);
        Assert.False(confirmDialogAfterCancel.ClassList.Contains("visible"));

        // Assert - Check Database: IsPaid should remain false (not changed)
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.False(entryFromDb.IsPaid);
    }

    [Fact]
    public async Task PaidCheckboxUncheck()
    {
        // Arrange - Create a test entry with paid = true (already checked)
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
            IsPaid = true
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup
        await Task.Delay(100);

        // Assert - Initially checkbox should be checked
        var paidCheckbox = cut.Find("input#paidCheckbox");
        Assert.NotNull(paidCheckbox);
        Assert.True(paidCheckbox.HasAttribute("checked"));

        // Assert - Confirm dialog should not be visible initially
        var confirmDialog = cut.Find("div.confirm-dialog-overlay");
        Assert.NotNull(confirmDialog);
        Assert.False(confirmDialog.ClassList.Contains("visible"));

        // Act - Click the paid checkbox to uncheck it
        await paidCheckbox.ClickAsync(new MouseEventArgs());

        // Wait for database save and UI update
        await Task.Delay(200);

        // Assert - Check UI: checkbox should now be unchecked (no confirmation dialog for unchecking)
        var paidCheckboxAfter = cut.Find("input#paidCheckbox");
        Assert.NotNull(paidCheckboxAfter);
        Assert.False(paidCheckboxAfter.HasAttribute("checked"));

        // Assert - Check UI: confirm dialog should remain hidden (no confirmation for unchecking)
        var confirmDialogAfter = cut.Find("div.confirm-dialog-overlay");
        Assert.NotNull(confirmDialogAfter);
        Assert.False(confirmDialogAfter.ClassList.Contains("visible"));

        // Assert - Check Database: IsPaid should be false
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.False(entryFromDb.IsPaid);
    }

    [Fact]
    public async Task EditMarkdownEditorText()
    {
        // Arrange - Create a test entry with no initial lesson notes
        var updatedNotes = "Test Lesson Notes";
        
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup and markdown editor to be ready
        await Task.Delay(1100); // Wait for isMarkdownReady delay

        // PHASE 1: Verify initial preview mode state
        // Assert - Initially should be in preview mode (not edit mode)
        var previewSection = cut.Find("div.editable-section:not(.show)");
        Assert.NotNull(previewSection);
        
        var editSection = cut.FindAll("div.editable-section.show").FirstOrDefault(e => 
            e.QuerySelector("button:contains('save')") != null);
        Assert.Null(editSection); // Edit section should not be visible

        // Assert - Preview content should be visible and edit button should be present
        var markdownPreview = cut.Find("div.markdown-preview");
        Assert.NotNull(markdownPreview);
        
        var editButton = cut.Find("button:contains('edit')");
        Assert.NotNull(editButton);

        // PHASE 2: Transition to edit mode
        // Act - Click the edit button to enter edit mode
        await editButton.ClickAsync(new MouseEventArgs());
        await Task.Delay(100);

        // Assert - Should now be in edit mode with proper UI elements visible
        var editSectionVisible = cut.FindAll("div.editable-section.show").FirstOrDefault(e => 
            e.QuerySelector("button:contains('save')") != null);
        Assert.NotNull(editSectionVisible);

        // Assert - Edit mode UI elements should be visible
        var saveButton = cut.Find("button:contains('save')");
        Assert.NotNull(saveButton);
        
        var cancelButton = cut.Find("button:contains('cancel')");
        Assert.NotNull(cancelButton);

        // Assert - Preview section should now be hidden
        var previewSectionHidden = cut.FindAll("div.editable-section.hide").FirstOrDefault(e => 
            e.QuerySelector("div.markdown-preview") != null);
        Assert.NotNull(previewSectionHidden);

        // PHASE 3: Simulate content editing
        // Act - Simulate updating the lesson notes content
        // Since we can't directly interact with the MarkdownEditor component in bUnit,
        // we'll use reflection to directly set the lessonNotes field to simulate
        // the user typing in the markdown editor
        var component = cut.Instance;
        var lessonNotesField = typeof(EntryModal).GetField("lessonNotes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.NotNull(lessonNotesField);
        lessonNotesField.SetValue(component, updatedNotes);

        // PHASE 4: Save and return to preview mode
        // Act - Click save button to save and exit edit mode
        await saveButton.ClickAsync(new MouseEventArgs());
        await Task.Delay(300); // Wait for database save and UI update

        // Assert - Should be back in preview mode
        var editSectionHiddenAfterSave = cut.FindAll("div.editable-section.hide").FirstOrDefault(e => 
            e.QuerySelector("button:contains('save')") != null);
        Assert.NotNull(editSectionHiddenAfterSave);

        var previewSectionVisibleAfterSave = cut.FindAll("div.editable-section.show").FirstOrDefault(e => 
            e.QuerySelector("div.markdown-preview") != null);
        Assert.NotNull(previewSectionVisibleAfterSave);

        // Assert - Edit button should be visible again (back to initial state)
        var editButtonAfterSave = cut.Find("button:contains('edit')");
        Assert.NotNull(editButtonAfterSave);

        // PHASE 5: Verify persistence to database and UI
        // Assert - Database should contain the updated notes
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.Equal(updatedNotes, entryFromDb.LessonNotes);

        // Assert - Entry model should also be updated
        Assert.Equal(updatedNotes, testEntry.LessonNotes);
        
        // Assert - UpdatedAt should be modified (shows save operation occurred)
        Assert.True(entryFromDb.UpdatedAt > testEntry.CreatedAt);
    }

    [Fact]
    public async Task CancelEditMarkdownEditorText()
    {
        // Arrange - Create a test entry with no initial lesson notes
        var updatedNotes = "Test Lesson Notes";
        
        var testEntry = new Entry
        {
            Id = Guid.NewGuid(),
            Content = "Test Entry",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Order = 1,
        };

        // Add to database
        _dbContext.Entries.Add(testEntry);
        _dbContext.SaveChanges();

        // Store the original UpdatedAt timestamp to verify it doesn't change
        var originalUpdatedAt = testEntry.UpdatedAt;

        // Act - Render the EntryModal component
        var cut = RenderComponent<EntryModal>(parameters => parameters
            .Add(p => p.IsVisible, true)
            .Add(p => p.Entry, testEntry)
            .Add(p => p.OnClose, EventCallback.Factory.Create(this, () => { }))
        );

        // Wait for initial setup and markdown editor to be ready
        await Task.Delay(1100); // Wait for isMarkdownReady delay

        // PHASE 1: Verify initial preview mode state
        var editButton = cut.Find("button:contains('edit')");
        Assert.NotNull(editButton);

        // PHASE 2: Transition to edit mode
        await editButton.ClickAsync(new MouseEventArgs());
        await Task.Delay(100);

        // Assert - Should now be in edit mode
        var saveButton = cut.Find("button:contains('save')");
        Assert.NotNull(saveButton);
        
        var cancelButton = cut.Find("button:contains('cancel')");
        Assert.NotNull(cancelButton);

        // PHASE 3: Simulate content editing (but don't save)
        // Use reflection to directly set the lessonNotes field to simulate user input
        var component = cut.Instance;
        var lessonNotesField = typeof(EntryModal).GetField("lessonNotes", 
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.NotNull(lessonNotesField);
        lessonNotesField.SetValue(component, updatedNotes);

        // PHASE 4: Cancel instead of saving
        await cancelButton.ClickAsync(new MouseEventArgs());
        await Task.Delay(300); // Wait for UI update

        // Assert - Should be back in preview mode
        var editButtonAfterCancel = cut.Find("button:contains('edit')");
        Assert.NotNull(editButtonAfterCancel);

        // PHASE 5: Verify NO persistence to database
        // Assert - Database should NOT contain the updated notes (should still be null)
        var entryFromDb = await _dbContext.Entries.FindAsync(testEntry.Id);
        Assert.NotNull(entryFromDb);
        Assert.Null(entryFromDb.LessonNotes); // Should remain null (no changes saved)

        // Assert - Entry model should also remain unchanged
        Assert.Null(testEntry.LessonNotes);
        
        // Assert - UpdatedAt should NOT be modified (no save operation occurred)
        Assert.Equal(originalUpdatedAt, entryFromDb.UpdatedAt);

        // Assert - The unsaved changes should not be in the database
        Assert.NotEqual(updatedNotes, entryFromDb.LessonNotes);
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
