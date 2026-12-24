namespace Intibak.Web.Domain;

public sealed class BelgeAyari
{
    public const int TekilId = 1;

    public int Id { get; set; } = TekilId;
    public required string Icerik { get; set; }
    public byte[] Surum { get; set; } = [];
}
