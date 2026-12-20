using System.ComponentModel.DataAnnotations;

namespace SignSakay.Models.Requests;

/// <summary>
/// What the commuter sends from the Check page (query string: ?from=..&amp;to=..&amp;text=..).
/// Model binding fills it in; the data annotations and Validate() below are checked automatically,
/// and the errors come back to the view through ModelState.
/// </summary>
public class CheckRequest : IValidatableObject
{
    [Display(Name = "Starting point")]
    [Range(1, int.MaxValue, ErrorMessage = "Please choose your starting point.")]
    public int? From { get; set; }

    [Display(Name = "Destination")]
    [Range(1, int.MaxValue, ErrorMessage = "Please choose your destination.")]
    public int? To { get; set; }

    [Display(Name = "Signboard")]
    [StringLength(120, ErrorMessage = "That's too long for a signboard (120 characters at most).")]
    public string? Text { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (From != null && To != null && From == To)
            yield return new ValidationResult("Your destination must be different from your starting point.", new[] { nameof(To) });
    }
}
