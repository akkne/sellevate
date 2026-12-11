using System.ComponentModel.DataAnnotations;

namespace Sellevate.Learning.Features.DialogReviews.Models;

public sealed class DialogMessageComment
{
    [Range(0, int.MaxValue)]
    public required int MessageIndex { get; init; }

    [Required, MaxLength(8000)]
    public required string QuotedText { get; init; }

    [Required, MaxLength(4000)]
    public required string Comment { get; init; }
}
