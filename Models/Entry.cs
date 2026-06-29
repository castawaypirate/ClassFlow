using System;
using System.ComponentModel.DataAnnotations;

namespace ClassFlow.Models;

public class Entry
{
    [Key]
    public Guid Id { get; set; }
    
    [Required]
    public string Content { get; set; } = "";
    
    public DateTime CreatedAt { get; set; }
    
    public DateTime UpdatedAt { get; set; }

    public int Order { get; set; }

    public List<string>? Subjects { get; set; }
    
    public int? Minutes { get; set; }

    public DateTime? TimerStartedAt { get; set; }

    public int AccumulatedSeconds { get; set; }

    public bool? IsPaid { get; set; }
    
    public string? LessonNotes { get; set; }
}