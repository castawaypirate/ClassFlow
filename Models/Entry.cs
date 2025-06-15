using System.ComponentModel.DataAnnotations;

namespace HourBook.Models;

public class Entry
{
    [Key]
    public Guid Id { get; set; }
    
    [Required]
    public string Content { get; set; } = "";
    
    public DateTime CreatedAt { get; set; }
    
    public DateTime UpdatedAt { get; set; }

    public int Order { get; set; }
}