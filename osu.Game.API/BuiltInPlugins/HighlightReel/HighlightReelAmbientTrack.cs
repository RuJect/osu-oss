// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using osu.Framework.Audio;
using osu.Framework.Audio.Track;
using osu.Framework.Bindables;
using osu.Framework.IO.Stores;

namespace osu.Game.API.BuiltInPlugins.HighlightReel
{
    /// <summary>
    /// Generates a short, seamlessly looping ambient pad in memory so the highlight reel has
    /// its own dynamic soundscape without shipping additional audio resources.
    /// </summary>
    internal static class HighlightReelAmbientWave
    {
        public const string RESOURCE_NAME = "highlight-reel-ambient";

        private const int sample_rate = 44100;
        private const int channels = 2;
        private const int bits_per_sample = 16;
        private const double duration_seconds = 6.0;

        public static byte[] Create()
        {
            int frameCount = (int)(sample_rate * duration_seconds);
            int dataSize = frameCount * channels * sizeof(short);
            byte[] bytes = new byte[44 + dataSize];

            using (var stream = new MemoryStream(bytes))
            using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)channels);
                writer.Write(sample_rate);
                writer.Write(sample_rate * channels * bits_per_sample / 8);
                writer.Write((short)(channels * bits_per_sample / 8));
                writer.Write((short)bits_per_sample);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);

                // Every harmonic and modulation completes a whole number of cycles per loop, keeping the
                // loop boundary click-free.
                const int partials = 5;
                double[] cycles = new double[partials];
                double[] baseHz = { 110.00, 164.81, 220.00, 329.63, 55.00 };

                for (int i = 0; i < partials; i++)
                    cycles[i] = Math.Round(baseHz[i] * duration_seconds);

                for (int frame = 0; frame < frameCount; frame++)
                {
                    double loopPhase = frame / (double)frameCount;
                    double pad = 0;

                    for (int i = 0; i < partials; i++)
                    {
                        // Slightly detuned paired partial creates slow movement while staying periodic.
                        double partialCycles = cycles[i] + (i % 2 == 0 ? 1 : -1) * (i + 1);
                        double lfoCycles = 2 * (i + 1);
                        double lfo = 0.55 + 0.45 * Math.Sin(2 * Math.PI * lfoCycles * loopPhase);
                        pad += Math.Sin(2 * Math.PI * partialCycles * loopPhase) * lfo / partials;
                    }

                    // Soft high harmonics add shimmer without breaking loop continuity.
                    pad += Math.Sin(2 * Math.PI * 6 * loopPhase) * 0.06;
                    pad += Math.Sin(2 * Math.PI * 3 * loopPhase) * 0.04;

                    double envelope = 0.65 + 0.35 * Math.Sin(2 * Math.PI * 2 * loopPhase);
                    double sample = Math.Clamp(pad * envelope * 0.32, -1, 1);

                    short pcm = (short)(sample * short.MaxValue);
                    writer.Write(pcm);
                    writer.Write(pcm);
                }
            }

            return bytes;
        }
    }

    internal sealed class HighlightReelAmbientStore : IResourceStore<byte[]>
    {
        private readonly byte[] data = HighlightReelAmbientWave.Create();

        public byte[] Get(string name) => name == HighlightReelAmbientWave.RESOURCE_NAME || name == $"{HighlightReelAmbientWave.RESOURCE_NAME}.wav" ? data : Array.Empty<byte>();

        public System.Threading.Tasks.Task<byte[]> GetAsync(string name, System.Threading.CancellationToken cancellationToken = default)
            => System.Threading.Tasks.Task.FromResult(Get(name));

        public Stream GetStream(string name) => new MemoryStream(Get(name), writable: false);

        public IEnumerable<string> GetAvailableResources() => new[] { $"{HighlightReelAmbientWave.RESOURCE_NAME}.wav" };

        public void Dispose()
        {
        }
    }

    internal sealed class HighlightReelAmbientTrack : IDisposable
    {
        private readonly HighlightReelAmbientStore store;
        private readonly ITrackStore trackStore;
        private bool disposed;
        private readonly Track track;
        private readonly BindableDouble volumeBindable = new BindableDouble();

        public double Volume
        {
            get => volumeBindable.Value;
            set => volumeBindable.Value = Math.Clamp(value, 0, 1);
        }

        public HighlightReelAmbientTrack(AudioManager audioManager)
        {
            store = new HighlightReelAmbientStore();

            trackStore = audioManager.GetTrackStore(store);
            try
            {
                track = trackStore.Get(HighlightReelAmbientWave.RESOURCE_NAME);
                track.Looping = true;
                track.AddAdjustment(AdjustableProperty.Volume, volumeBindable);
            }
            catch
            {
                trackStore.Dispose();
                store.Dispose();
                throw;
            }
        }

        public void Start()
        {
            track.Start();
        }

        public void Stop()
        {
            track.Stop();
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            try
            {
                track.Stop();
                track.RemoveAdjustment(AdjustableProperty.Volume, volumeBindable);
            }
            finally
            {
                track.Dispose();
                trackStore.Dispose();
                store.Dispose();
            }
        }
    }
}
