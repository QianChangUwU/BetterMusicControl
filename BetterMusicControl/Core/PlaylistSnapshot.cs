namespace BetterMusicControl.Core;

public sealed record PlaylistItem(string Id, string Title, string Artist);

public sealed class PlaylistSnapshot
{
    public List<PlaylistItem> Items { get; set; } = [];
    public int CurrentIndex { get; set; } = -1;
    public string PlaylistName { get; set; } = string.Empty;
}
