using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal sealed class Vlc : IDisposable
{
    private IntPtr instance;
    private IntPtr player;

    public Vlc(IntPtr window)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VideoLAN", "VLC");
        if (LoadLibraryEx(Path.Combine(folder, "libvlc.dll"), IntPtr.Zero, 0x00001100) == IntPtr.Zero)
            throw new InvalidOperationException("Install VLC 3 (64-bit) in its default folder.");
        instance = libvlc_new(0, IntPtr.Zero);
        if (instance != IntPtr.Zero) player = libvlc_media_player_new(instance);
        if (player == IntPtr.Zero)
        {
            Dispose();
            throw new InvalidOperationException("VLC could not start.");
        }
        libvlc_media_player_set_hwnd(player, window);
        libvlc_video_set_key_input(player, 0);
        libvlc_video_set_mouse_input(player, 0);
    }

    public void Play(Uri url)
    {
        var media = libvlc_media_new_location(instance, Encoding.UTF8.GetBytes(url.AbsoluteUri + "\0"));
        if (media == IntPtr.Zero) throw new InvalidOperationException("VLC could not open this stream.");
        try
        {
            libvlc_media_player_stop(player);
            libvlc_media_player_set_media(player, media);
            if (libvlc_media_player_play(player) != 0)
                throw new InvalidOperationException("VLC could not start playback.");
        }
        finally { libvlc_media_release(media); }
    }

    public void Stop() { libvlc_media_player_stop(player); }
    public void SeekRelative(long milliseconds)
    {
        if (libvlc_media_player_is_seekable(player) == 0) return;
        var time = libvlc_media_player_get_time(player);
        var duration = libvlc_media_player_get_length(player);
        if (time < 0) return;
        var target = Math.Max(0, time + milliseconds);
        if (duration > 0) target = Math.Min(target, duration - 1);
        libvlc_media_player_set_time(player, target);
    }

    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int libvlc_media_player_is_seekable(IntPtr player);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern long libvlc_media_player_get_time(IntPtr player);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern long libvlc_media_player_get_length(IntPtr player);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_media_player_set_time(IntPtr player, long time);
    public void Volume(int value) { libvlc_audio_set_volume(player, value); }
    public int State { get { return libvlc_media_player_get_state(player); } }
    public string Resolution
    {
        get
        {
            uint width, height;
            return libvlc_video_get_size(player, 0, out width, out height) == 0 && width != 0
                ? width + " × " + height : "";
        }
    }

    public void Dispose()
    {
        if (player != IntPtr.Zero)
        {
            Stop();
            libvlc_media_player_release(player);
            player = IntPtr.Zero;
        }
        if (instance != IntPtr.Zero)
        {
            libvlc_release(instance);
            instance = IntPtr.Zero;
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryEx(string name, IntPtr file, uint flags);

    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr libvlc_new(int argc, IntPtr argv);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_release(IntPtr instance);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr libvlc_media_new_location(IntPtr instance, byte[] url);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_media_release(IntPtr media);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern IntPtr libvlc_media_player_new(IntPtr instance);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_media_player_release(IntPtr player);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_media_player_set_hwnd(IntPtr player, IntPtr window);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_media_player_set_media(IntPtr player, IntPtr media);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int libvlc_media_player_play(IntPtr player);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_media_player_stop(IntPtr player);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int libvlc_media_player_get_state(IntPtr player);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_video_set_key_input(IntPtr player, uint enabled);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern void libvlc_video_set_mouse_input(IntPtr player, uint enabled);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int libvlc_audio_set_volume(IntPtr player, int volume);
    [DllImport("libvlc.dll", CallingConvention = CallingConvention.Cdecl)] private static extern int libvlc_video_get_size(IntPtr player, uint index, out uint width, out uint height);
}

