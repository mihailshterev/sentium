using System.ComponentModel.DataAnnotations;

namespace Sentium.Identity.Features.Account;

/// <param name="FirstName">Optional at sign-up; the welcome flow's profile step asks for it.</param>
internal sealed record RegisterRequest(
    [Required, MinLength(3), MaxLength(64)] string UserName,
    [Required] string Password,
    [MaxLength(100)] string? FirstName = null,
    [MaxLength(100)] string? LastName = null);
