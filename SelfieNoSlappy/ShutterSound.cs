using System;
using System.IO;
using System.Runtime.InteropServices;

namespace PhoneSelfie;

/// <summary>The click as a photo's taken, played by Windows from memory.</summary>
internal sealed class ShutterSound(Settings config) : IDisposable {
    [DllImport("winmm.dll", EntryPoint = "PlaySoundW")] private static extern bool PlaySound(nint sound, nint module, uint flags);
    private const uint Async = 0x1, NoDefault = 0x2, Memory = 0x4;

    private nint playing;   // (kept while it plays)

    internal void Play() {
        if(!config.ShutterSound || config.ShutterVolume <= 0) return;
        try {
            using var stream = typeof(ShutterSound).Assembly.GetManifestResourceStream("PhoneSelfie.Sounds.shutter.wav");
            if(stream == null) return;
            using var all = new MemoryStream();
            stream.CopyTo(all);
            var wav = all.ToArray();
            Quieter(wav, Math.Clamp(config.ShutterVolume, 0, 1));
            Stop();
            playing = Marshal.AllocHGlobal(wav.Length);
            Marshal.Copy(wav, 0, playing, wav.Length);
            PlaySound(playing, 0, Async | NoDefault | Memory);
        } catch(Exception ex) { Log.Warning($"[phone] shutter: {ex.Message}"); }
    }

    /// <summary>A 16-bit wav's samples turned down.</summary>
    internal static void Quieter(byte[] wav, float volume) {
        for(var at = 12; at + 8 <= wav.Length; ) {
            var size = BitConverter.ToInt32(wav, at + 4);
            if(size < 0) return;
            if(wav[at] == 'd' && wav[at + 1] == 'a' && wav[at + 2] == 't' && wav[at + 3] == 'a') {
                var samples = MemoryMarshal.Cast<byte, short>(wav.AsSpan(at + 8, Math.Min(size, wav.Length - at - 8) & ~1));
                foreach(ref var sample in samples) sample = (short)(sample * volume);
                return;
            }
            at += 8 + size + (size & 1);
        }
    }

    private void Stop() {
        if(playing == 0) return;
        PlaySound(0, 0, 0);
        Marshal.FreeHGlobal(playing);
        playing = 0;
    }

    public void Dispose() => Stop();
}
