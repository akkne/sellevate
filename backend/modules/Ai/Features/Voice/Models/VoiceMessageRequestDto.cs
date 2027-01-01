using System.ComponentModel.DataAnnotations;

namespace Sellevate.Ai.Features.Voice.Models;

public sealed class VoiceMessageRequestDto
{
    public Guid Connection { get; set; }

    [Required]
    [MaxLength(4000)]
    public string Transcript { get; set; } = null!;
}
