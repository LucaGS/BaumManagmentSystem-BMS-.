using Microsoft.EntityFrameworkCore;

namespace DotNet8.WebApi.Entities
{
    public static class AccountRequestStatus
    {
        public const string Open = "open";
        public const string Approved = "approved";
        public const string Rejected = "rejected";
        public static readonly string[] All = { Open, Approved, Rejected };
    }

    /// <summary>
    /// Anfrage für ein Konto aus dem Frontend. Selbst registrieren ist abgeschaltet;
    /// ein Admin legt das Konto im Admin-Dashboard an und verknüpft es hier.
    /// </summary>
    [Index(nameof(Status), nameof(CreatedAt))]
    [Index(nameof(Email))]
    public class AccountRequest
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Company { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Status { get; set; } = AccountRequestStatus.Open;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string IpAddress { get; set; } = string.Empty;
        public DateTime? HandledAt { get; set; }
        public string HandledBy { get; set; } = string.Empty;
        /// <summary>Konto, das für diese Anfrage angelegt wurde.</summary>
        public int? CreatedUserId { get; set; }
        /// <summary>Interne Notiz, z. B. Grund einer Ablehnung.</summary>
        public string Note { get; set; } = string.Empty;
    }
}
