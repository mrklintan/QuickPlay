using QuickPlay.Audio;
namespace QuickPlay.Desktop.Player;

internal sealed class PlayerState(PlaybackController playback)
{
    public string? Track => playback.CurrentTrack?.FilePath;
    public bool IsPlaying => playback.IsPlaying;
    public event Action? StateChanged;
    public void Refresh() => StateChanged?.Invoke();
}
