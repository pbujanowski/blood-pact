using BloodPact.Core.Audio;
using BloodPact.Core.Settings;
using Microsoft.Xna.Framework.Audio;

namespace BloodPact.Client.Audio;

/// <summary>Looping procedural background tracks driven by the moon cycle.</summary>
public enum BgmTrack : byte
{
    VesperNight = 0,
    BloodMoon = 1
}

/// <summary>
/// Builds every audio asset in memory as deterministic 16-bit PCM and owns the
/// reusable playback voices used by the game loop. No data is loaded from disk.
/// </summary>
public sealed class ProceduralAudioBank : IDisposable
{
    public const int SampleRate = 44100;
    private const int SfxKeyCount = (int)SfxKey.UiClick + 1;
    private const int VoicesPerSfx = 4;
    private const int LoopSeconds = 16;

    private readonly SoundEffect[] _effects = new SoundEffect[SfxKeyCount];
    private readonly SoundEffectInstance[][] _voices = new SoundEffectInstance[SfxKeyCount][];
    private readonly int[] _nextVoice = new int[SfxKeyCount];
    private const int BgmTrackCount = 2;
    private readonly SoundEffect[] _musicEffects = new SoundEffect[BgmTrackCount];
    private readonly SoundEffectInstance[] _musicInstances = new SoundEffectInstance[BgmTrackCount];

    private float _masterGain = 0.8f;
    private float _sfxGain = 0.8f;
    private float _musicGain = 0.7f;
    private bool _disposed;

    public BgmTrack ActiveBgm { get; private set; } = BgmTrack.VesperNight;

    public ProceduralAudioBank()
    {
        for (var key = 0; key < SfxKeyCount; key++)
        {
            var effect = new SoundEffect(
                CreateSfxPcm((SfxKey)key),
                SampleRate,
                AudioChannels.Mono);
            _effects[key] = effect;

            var voices = new SoundEffectInstance[VoicesPerSfx];
            for (var voice = 0; voice < voices.Length; voice++)
            {
                voices[voice] = effect.CreateInstance();
                voices[voice].Volume = _sfxGain;
            }

            _voices[key] = voices;
        }

        for (var track = 0; track < BgmTrackCount; track++)
        {
            var effect = new SoundEffect(
                CreateAmbientMusicPcm((BgmTrack)track),
                SampleRate,
                AudioChannels.Stereo);
            _musicEffects[track] = effect;

            var instance = effect.CreateInstance();
            instance.IsLooped = true;
            instance.Volume = _musicGain;
            _musicInstances[track] = instance;
        }

        _musicInstances[(int)ActiveBgm].Play();
    }

    /// <summary>
    /// Switches the looping background track. The call is a no-op when the track
    /// is already active, so it can be issued every frame without allocations.
    /// </summary>
    public void SetBgmTrack(BgmTrack track)
    {
        if (_disposed || track == ActiveBgm || (byte)track >= BgmTrackCount)
        {
            return;
        }

        _musicInstances[(int)ActiveBgm].Stop();
        ActiveBgm = track;

        var next = _musicInstances[(int)track];
        next.Volume = _musicGain;
        if (_musicGain > 0f)
        {
            next.Play();
        }
    }

    public void PlaySfx(SfxKey key, float pitchOffset = 0f)
    {
        if (_disposed || (byte)key > (byte)SfxKey.UiClick)
        {
            return;
        }

        var voices = _voices[(int)key];
        var index = _nextVoice[(int)key];
        _nextVoice[(int)key] = (index + 1) % voices.Length;

        var instance = voices[index];
        instance.Stop();
        instance.Volume = _sfxGain;
        instance.Pitch = float.IsFinite(pitchOffset) ? Math.Clamp(pitchOffset, -1f, 1f) : 0f;
        instance.Play();
    }

    public void ApplySettings(AudioSettings settings)
    {
        if (_disposed)
        {
            return;
        }

        var normalized = settings.Normalized();
        var master = normalized.Muted ? 0f : normalized.MasterVolume / 100f;
        _masterGain = master;
        _sfxGain = master * (normalized.SfxVolume / 100f);
        _musicGain = master * (normalized.MusicVolume / 100f);

        for (var key = 0; key < _voices.Length; key++)
        {
            var voices = _voices[key];
            for (var voice = 0; voice < voices.Length; voice++)
            {
                voices[voice].Volume = _sfxGain;
            }
        }

        for (var track = 0; track < _musicInstances.Length; track++)
        {
            var instance = _musicInstances[track];
            instance.Volume = _musicGain;
            if (_musicGain <= 0f)
            {
                instance.Pause();
            }
            else if (track == (int)ActiveBgm && instance.State == SoundState.Paused)
            {
                instance.Resume();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        for (var track = 0; track < BgmTrackCount; track++)
        {
            _musicInstances[track].Dispose();
            _musicEffects[track].Dispose();
        }

        for (var key = 0; key < _voices.Length; key++)
        {
            var voices = _voices[key];
            for (var voice = 0; voice < voices.Length; voice++)
            {
                voices[voice].Dispose();
            }

            _effects[key].Dispose();
        }
    }

    private static byte[] CreateSfxPcm(SfxKey key)
    {
        var spec = SfxSpec.For(key);
        var sampleCount = Math.Max(1, (int)(spec.DurationSeconds * SampleRate));
        var samples = new float[sampleCount];
        var noiseState = (uint)(0x9E3779B9u * (uint)(key + 1));
        var filteredNoise = 0f;
        var maximum = 0f;

        for (var i = 0; i < sampleCount; i++)
        {
            var time = i / (float)SampleRate;
            var progress = i / (float)sampleCount;
            var frequency = spec.StartFrequency + (spec.EndFrequency - spec.StartFrequency) * progress;
            var phase = 2f * MathF.PI * frequency * time;
            var tone = MathF.Sin(phase) + 0.45f * MathF.Sin(phase * 2f);

            var noise = NextNoise(ref noiseState);
            filteredNoise += (noise - filteredNoise) * spec.NoiseLowPass;

            var attack = progress < spec.AttackFraction
                ? progress / MathF.Max(0.0001f, spec.AttackFraction)
                : 1f;
            var envelope = attack * MathF.Exp(-spec.Decay * progress);

            var sample = (tone * spec.ToneMix + filteredNoise * spec.NoiseMix) * envelope;
            if (spec.TremoloDepth > 0f)
            {
                sample *= 1f - spec.TremoloDepth
                    + spec.TremoloDepth * MathF.Sin(2f * MathF.PI * spec.TremoloHz * time);
            }

            if (key == SfxKey.FeedBite)
            {
                sample += MathF.Sin(2f * MathF.PI * 55f * time) * MathF.Exp(-14f * progress) * 0.5f;
            }
            else if (key == SfxKey.QuestComplete)
            {
                sample = RenderQuestComplete(time);
            }
            else if (key == SfxKey.UiClick)
            {
                sample = MathF.Sin(2f * MathF.PI * 1400f * time) * MathF.Exp(-45f * progress) * 0.7f;
            }

            samples[i] = sample;
            maximum = MathF.Max(maximum, MathF.Abs(sample));
        }

        var scale = maximum > 0.85f ? 0.85f / maximum : 1f;
        var pcm = new byte[sampleCount * sizeof(short)];
        for (var i = 0; i < sampleCount; i++)
        {
            var value = (short)Math.Clamp(samples[i] * scale * short.MaxValue, short.MinValue, short.MaxValue);
            pcm[i * 2] = (byte)value;
            pcm[i * 2 + 1] = (byte)(value >> 8);
        }

        return pcm;
    }

    private static float RenderQuestComplete(float time)
    {
        // D-minor arpeggio: D4, F4, A4, D5 with overlapping exponential tails.
        ReadOnlySpan<float> notes = [293.66f, 349.23f, 440f, 587.33f];
        var sample = 0f;
        for (var note = 0; note < notes.Length; note++)
        {
            var localTime = time - note * 0.16f;
            if (localTime < 0f)
            {
                continue;
            }

            sample += MathF.Sin(2f * MathF.PI * notes[note] * localTime)
                * MathF.Exp(-5.5f * localTime) * 0.32f;
        }

        return sample;
    }

    private static byte[] CreateAmbientMusicPcm(BgmTrack track)
    {
        var bloodMoon = track == BgmTrack.BloodMoon;
        var samplesPerChannel = SampleRate * LoopSeconds;
        var pcm = new byte[samplesPerChannel * 2 * sizeof(short)];
        var leftNoise = CreateSeamlessNoise(
            samplesPerChannel,
            seed: bloodMoon ? 0x7B1D4C2Fu : 0xA511E9B3u);
        var rightNoise = CreateSeamlessNoise(
            samplesPerChannel,
            seed: bloodMoon ? 0x2C9F63A7u : 0x63D83595u);

        var d2 = LoopFrequency(bloodMoon ? 69.3f : 73.42f, samplesPerChannel);
        var a2 = LoopFrequency(bloodMoon ? 103.83f : 110f, samplesPerChannel);
        var d3 = LoopFrequency(bloodMoon ? 138.59f : 146.83f, samplesPerChannel);
        var f3 = LoopFrequency(bloodMoon ? 164.81f : 174.61f, samplesPerChannel);
        var a3 = LoopFrequency(bloodMoon ? 207.65f : 220f, samplesPerChannel);
        var lfo = LoopFrequency(bloodMoon ? 0.375f : 0.1875f, samplesPerChannel);
        var pulse = bloodMoon ? LoopFrequency(1.5f, samplesPerChannel) : 0f;

        for (var i = 0; i < samplesPerChannel; i++)
        {
            var time = i / (float)SampleRate;
            var swell = 0.72f + 0.28f * MathF.Sin(2f * MathF.PI * lfo * time);
            var organLeft =
                MathF.Sin(2f * MathF.PI * d2 * time) * 0.34f +
                MathF.Sin(2f * MathF.PI * d2 * 2f * time + 0.3f) * 0.14f +
                MathF.Sin(2f * MathF.PI * d3 * time + 0.8f) * 0.11f +
                MathF.Sin(2f * MathF.PI * f3 * time + 1.7f) * 0.08f +
                MathF.Sin(2f * MathF.PI * a2 * time + 2.1f) * 0.09f;
            var organRight =
                MathF.Sin(2f * MathF.PI * d2 * time + 0.12f) * 0.34f +
                MathF.Sin(2f * MathF.PI * d2 * 2f * time + 0.45f) * 0.14f +
                MathF.Sin(2f * MathF.PI * a3 * time + 1.1f) * 0.07f +
                MathF.Sin(2f * MathF.PI * f3 * time + 1.9f) * 0.08f +
                MathF.Sin(2f * MathF.PI * a2 * time + 2.6f) * 0.09f;

            if (bloodMoon)
            {
                var throb = 0.75f + 0.25f * MathF.Sin(2f * MathF.PI * pulse * time);
                organLeft *= throb;
                organRight *= throb;
            }

            var left = Math.Clamp(organLeft * swell + leftNoise[i] * 0.11f, -0.95f, 0.95f);
            var right = Math.Clamp(organRight * swell + rightNoise[i] * 0.11f, -0.95f, 0.95f);

            var offset = i * 4;
            WritePcm16(pcm, offset, left);
            WritePcm16(pcm, offset + 2, right);
        }

        return pcm;
    }

    private static float[] CreateSeamlessNoise(int sampleCount, uint seed)
    {
        var noise = new float[sampleCount];
        var state = seed;
        var filtered = 0f;
        for (var i = 0; i < sampleCount; i++)
        {
            var white = NextNoise(ref state);
            filtered += (white - filtered) * 0.06f;
            noise[i] = filtered;
        }

        // Crossfade the tail into the head so the 16-second loop boundary is silent-free.
        var fade = SampleRate / 2;
        for (var i = 0; i < fade; i++)
        {
            var weight = i / (float)fade;
            noise[i] = noise[i] * weight + noise[sampleCount - fade + i] * (1f - weight);
        }

        return noise;
    }

    private static float LoopFrequency(float target, int samplesPerLoop)
    {
        var cycles = MathF.Round(target * samplesPerLoop / SampleRate);
        return MathF.Max(1f, cycles) * SampleRate / samplesPerLoop;
    }

    private static void WritePcm16(byte[] buffer, int offset, float value)
    {
        var sample = (short)Math.Clamp(value * short.MaxValue, short.MinValue, short.MaxValue);
        buffer[offset] = (byte)sample;
        buffer[offset + 1] = (byte)(sample >> 8);
    }

    private static float NextNoise(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state / (float)uint.MaxValue) * 2f - 1f;
    }

    private readonly struct SfxSpec
    {
        public SfxSpec(
            float durationSeconds,
            float startFrequency,
            float endFrequency,
            float toneMix,
            float noiseMix,
            float decay,
            float attackFraction,
            float noiseLowPass,
            float tremoloDepth = 0f,
            float tremoloHz = 0f)
        {
            DurationSeconds = durationSeconds;
            StartFrequency = startFrequency;
            EndFrequency = endFrequency;
            ToneMix = toneMix;
            NoiseMix = noiseMix;
            Decay = decay;
            AttackFraction = attackFraction;
            NoiseLowPass = noiseLowPass;
            TremoloDepth = tremoloDepth;
            TremoloHz = tremoloHz;
        }

        public float DurationSeconds { get; }
        public float StartFrequency { get; }
        public float EndFrequency { get; }
        public float ToneMix { get; }
        public float NoiseMix { get; }
        public float Decay { get; }
        public float AttackFraction { get; }
        public float NoiseLowPass { get; }
        public float TremoloDepth { get; }
        public float TremoloHz { get; }

        public static SfxSpec For(SfxKey key) => key switch
        {
            SfxKey.MeleeSlash => new(0.24f, 900f, 180f, 0.35f, 0.85f, 5f, 0.01f, 0.32f),
            SfxKey.MeleeHit => new(0.18f, 165f, 60f, 0.85f, 0.4f, 8f, 0.005f, 0.5f),
            SfxKey.MistDash => new(0.34f, 220f, 880f, 0.2f, 0.9f, 2.6f, 0.02f, 0.14f),
            SfxKey.FeedBite => new(0.24f, 240f, 80f, 0.55f, 0.7f, 7f, 0.01f, 0.45f),
            SfxKey.BloodFrenzy => new(0.72f, 88f, 150f, 0.85f, 0.3f, 1.6f, 0.06f, 0.22f, 0.22f, 6.5f),
            SfxKey.CrimsonLance => new(0.46f, 300f, 1200f, 0.9f, 0.2f, 3.2f, 0.01f, 0.4f),
            SfxKey.ShadowStep => new(0.46f, 720f, 120f, 0.7f, 0.5f, 3.6f, 0.01f, 0.25f),
            SfxKey.BeastHowl => new(0.9f, 132f, 88f, 0.9f, 0.25f, 1.4f, 0.08f, 0.35f, 0.18f, 4.5f),
            SfxKey.GhoulGrowl => new(0.68f, 72f, 112f, 0.75f, 0.42f, 2.1f, 0.05f, 0.3f, 0.15f, 7f),
            SfxKey.HunterShout => new(0.5f, 410f, 320f, 0.7f, 0.45f, 3.4f, 0.02f, 0.4f),
            SfxKey.QuestComplete => new(1.25f, 293.66f, 587.33f, 0.9f, 0.05f, 1.4f, 0.02f, 0.5f),
            SfxKey.UiClick => new(0.07f, 1700f, 1200f, 0.6f, 0.2f, 10f, 0.01f, 0.6f),
            _ => new(0.2f, 440f, 220f, 0.5f, 0.5f, 6f, 0.01f, 0.4f)
        };
    }
}
