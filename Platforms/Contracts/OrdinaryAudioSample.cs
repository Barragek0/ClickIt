using System;
using System.IO;
using System.Text;

namespace ClickIt.Platforms.Contracts;

// Owns one standalone synthetic WAV; never creates or disposes a host sound controller.
internal sealed class OrdinaryAudioSample : IDisposable
{
    private const int SampleRate = 8000;
    private const int SampleCount = 1200;
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"ClickItOrdinaryAudio-{Guid.NewGuid():N}.wav");
    private bool _disposed;

    public string GetPath()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (File.Exists(_path))
            return _path;

        bool created = false;
        try
        {
            using var stream = new FileStream(_path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            created = true;
            using var writer = new BinaryWriter(stream, Encoding.ASCII);
            writer.Write("RIFF"u8);
            writer.Write(36 + SampleCount * 2);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(SampleCount * 2);
            for (int index = 0; index < SampleCount; index++)
            {
                // Quiet, short tone with a short fade to avoid sharp transients.
                double envelope = Math.Min(1.0, Math.Min(index, SampleCount - 1 - index) / 80.0);
                writer.Write((short)(1000 * envelope * Math.Sin(2 * Math.PI * 440 * index / SampleRate)));
            }
            return _path;
        }
        catch
        {
            if (created)
                File.Delete(_path);
            throw;
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            File.Delete(_path);
            _disposed = true;
        }
    }
}
