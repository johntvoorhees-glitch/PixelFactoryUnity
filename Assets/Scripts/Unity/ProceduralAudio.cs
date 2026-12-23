using UnityEngine;

namespace PixelFactory.Unity
{
    /// <summary>
    /// Procedural 8-bit/16-bit retro chiptune sound effects synthesizer.
    /// Generates all AudioClips at runtime via AudioClip.Create with zero external audio assets.
    /// </summary>
    public class ProceduralAudio : MonoBehaviour
    {
        private const int SampleRate = 44100;
        private const float MinRetriggerInterval = 0.025f;

        /// <summary>
        /// Optional singleton accessor populated on Awake when no instance is registered yet.
        /// </summary>
        public static ProceduralAudio Instance { get; private set; }

        [SerializeField]
        private bool muted;

        [SerializeField]
        [Range(0f, 1f)]
        private float masterVolume = 0.65f;

        private AudioSource _audioSource;
        private bool _initialized;

        private AudioClip _chopClip;
        private AudioClip _mineClip;
        private AudioClip _gemChimeClip;
        private AudioClip _placeClip;
        private AudioClip _rotateClip;
        private AudioClip _upgradeClip;
        private AudioClip _craftClip;
        private AudioClip _milestoneClip;
        private AudioClip _demolishClip;

        private float _lastChopTime = -1f;
        private float _lastMineTime = -1f;
        private float _lastGemChimeTime = -1f;
        private float _lastPlaceTime = -1f;
        private float _lastRotateTime = -1f;
        private float _lastUpgradeTime = -1f;
        private float _lastCraftTime = -1f;
        private float _lastMilestoneTime = -1f;
        private float _lastDemolishTime = -1f;

        /// <summary>
        /// When true, all procedural sound playback is silenced.
        /// </summary>
        public bool Muted
        {
            get { return muted; }
            set { muted = value; }
        }

        /// <summary>
        /// Master output gain multiplier clamped to [0, 1].
        /// </summary>
        public float MasterVolume
        {
            get { return masterVolume; }
            set { masterVolume = Mathf.Clamp01(value); }
        }

        /// <summary>
        /// Toggles the Muted state and returns the new value.
        /// </summary>
        public bool ToggleMute()
        {
            muted = !muted;
            return muted;
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            DestroyClip(ref _chopClip);
            DestroyClip(ref _mineClip);
            DestroyClip(ref _gemChimeClip);
            DestroyClip(ref _placeClip);
            DestroyClip(ref _rotateClip);
            DestroyClip(ref _upgradeClip);
            DestroyClip(ref _craftClip);
            DestroyClip(ref _milestoneClip);
            DestroyClip(ref _demolishClip);
            _initialized = false;
        }

        /// <summary>
        /// Plays a woody thump with a crisp bark snap (tree chopping).
        /// </summary>
        public void PlayChop()
        {
            EnsureInitialized();
            PlayWithCooldown(_chopClip, 0.90f, ref _lastChopTime);
        }

        /// <summary>
        /// Plays a crisp metallic pickaxe clink (ore mining).
        /// </summary>
        public void PlayMine()
        {
            EnsureInitialized();
            PlayWithCooldown(_mineClip, 0.85f, ref _lastMineTime);
        }

        /// <summary>
        /// Plays a sparkling crystalline high arpeggio chime (gem harvesting).
        /// </summary>
        public void PlayGemChime()
        {
            EnsureInitialized();
            PlayWithCooldown(_gemChimeClip, 0.80f, ref _lastGemChimeTime);
        }

        /// <summary>
        /// Plays a satisfying mechanical click-thud (placing a conveyor or machine).
        /// </summary>
        public void PlayPlace()
        {
            EnsureInitialized();
            PlayWithCooldown(_placeClip, 0.90f, ref _lastPlaceTime);
        }

        /// <summary>
        /// Plays a short crisp ratchet tick (rotating a tile or ghost preview).
        /// </summary>
        public void PlayRotate()
        {
            EnsureInitialized();
            PlayWithCooldown(_rotateClip, 0.70f, ref _lastRotateTime);
        }

        /// <summary>
        /// Plays an ascending celebratory 3-note chiptune fanfare (machine upgrade).
        /// </summary>
        public void PlayUpgrade()
        {
            EnsureInitialized();
            PlayWithCooldown(_upgradeClip, 0.85f, ref _lastUpgradeTime);
        }

        /// <summary>
        /// Plays a bright double-beep confirmation (machine crafting or manual processing).
        /// </summary>
        public void PlayCraft()
        {
            EnsureInitialized();
            PlayWithCooldown(_craftClip, 0.80f, ref _lastCraftTime);
        }

        /// <summary>
        /// Plays an epic 5-note victory chord arpeggio (progression milestone unlocked).
        /// </summary>
        public void PlayMilestone()
        {
            EnsureInitialized();
            PlayWithCooldown(_milestoneClip, 0.95f, ref _lastMilestoneTime);
        }

        /// <summary>
        /// Plays a low descending crunch (removing or demolishing a machine).
        /// </summary>
        public void PlayDemolish()
        {
            EnsureInitialized();
            PlayWithCooldown(_demolishClip, 0.90f, ref _lastDemolishTime);
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
            }

            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;
            _audioSource.volume = 1f;

            _chopClip = SynthesizeChop();
            _mineClip = SynthesizeMine();
            _gemChimeClip = SynthesizeGemChime();
            _placeClip = SynthesizePlace();
            _rotateClip = SynthesizeRotate();
            _upgradeClip = SynthesizeUpgrade();
            _craftClip = SynthesizeCraft();
            _milestoneClip = SynthesizeMilestone();
            _demolishClip = SynthesizeDemolish();

            _initialized = true;
        }

        private void PlayWithCooldown(AudioClip clip, float volumeScale, ref float lastPlayTime)
        {
            if (muted || clip == null || _audioSource == null)
            {
                return;
            }

            float now = Time.time;
            if (lastPlayTime >= 0f && (now - lastPlayTime) < MinRetriggerInterval)
            {
                return;
            }

            lastPlayTime = now;
            _audioSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale * masterVolume));
        }

        private static void DestroyClip(ref AudioClip clip)
        {
            if (clip != null)
            {
                Destroy(clip);
                clip = null;
            }
        }

        // --------------------------------------------------------------------
        // Procedural Chiptune Synthesizers
        // --------------------------------------------------------------------

        private static AudioClip SynthesizeChop()
        {
            const float duration = 0.115f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            float bodyPhase = 0f;
            float snapPhase = 0f;
            uint rng = 0x51C0FFEEu;
            float prevNoise = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float norm = (float)i / count;

                // Woody body thump: fast pitch-dropping triangle wave
                float bodyFreq = Mathf.Lerp(210f, 64f, Mathf.Pow(norm, 0.55f));
                bodyPhase += bodyFreq / SampleRate;
                float bodyEnv = Mathf.Exp(-t * 26f);
                float body = TriangleWave(bodyPhase) * bodyEnv * 0.72f;

                // Crisp wood snap: short square transient + high-passed noise burst
                float snapFreq = Mathf.Lerp(460f, 175f, Mathf.Clamp01(t / 0.032f));
                snapPhase += snapFreq / SampleRate;
                float snapEnv = t < 0.035f ? Mathf.Exp(-t * 78f) : 0f;
                float rawNoise = NextNoise(ref rng);
                float crispNoise = rawNoise - prevNoise * 0.65f;
                prevNoise = rawNoise;
                float snap = (SquareWave(snapPhase, 0.35f) * 0.40f + crispNoise * 0.60f) * snapEnv * 0.55f;

                float sample = (body + snap) * EdgeEnvelope(i, count, 48, 220);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_Chop", data);
        }

        private static AudioClip SynthesizeMine()
        {
            const float duration = 0.16f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            float p1 = 0f;
            float p2 = 0f;
            float p3 = 0f;
            float lowPhase = 0f;
            uint rng = 0xA1E70021u;
            float prevNoise = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;

                // Inharmonic metallic partials for crisp pickaxe ring
                p1 += 1240f / SampleRate;
                p2 += 1895f / SampleRate;
                p3 += 2810f / SampleRate;

                float ringEnv1 = Mathf.Exp(-t * 20f);
                float ringEnv2 = Mathf.Exp(-t * 28f);
                float ringEnv3 = Mathf.Exp(-t * 36f);

                float metal =
                    SquareWave(p1, 0.25f) * ringEnv1 * 0.34f +
                    TriangleWave(p2) * ringEnv2 * 0.32f +
                    SquareWave(p3, 0.18f) * ringEnv3 * 0.18f;

                // Short impact strike transient
                float lowFreq = Mathf.Lerp(260f, 110f, Mathf.Clamp01(t / 0.028f));
                lowPhase += lowFreq / SampleRate;
                float strikeEnv = Mathf.Exp(-t * 95f);
                float rawNoise = NextNoise(ref rng);
                float hpNoise = rawNoise - prevNoise * 0.75f;
                prevNoise = rawNoise;
                float strike = (TriangleWave(lowPhase) * 0.55f + hpNoise * 0.45f) * strikeEnv * 0.55f;

                float sample = (metal + strike) * EdgeEnvelope(i, count, 32, 320);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_Mine", data);
        }

        private static AudioClip SynthesizeGemChime()
        {
            const float duration = 0.29f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            // Sparkling C6 -> E6 -> G6 -> C7 crystalline arpeggio
            float[] freqs = { 1046.50f, 1318.51f, 1567.98f, 2093.00f };
            float[] starts = { 0.000f, 0.042f, 0.084f, 0.126f };
            float[] decays = { 18f, 17f, 16f, 11.5f };

            float[] mainPhases = new float[freqs.Length];
            float[] shimmerPhases = new float[freqs.Length];

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float sum = 0f;

                for (int n = 0; n < freqs.Length; n++)
                {
                    float localT = t - starts[n];
                    if (localT < 0f)
                    {
                        continue;
                    }

                    mainPhases[n] += freqs[n] / SampleRate;
                    shimmerPhases[n] += (freqs[n] * 2f) / SampleRate;

                    float attack = Mathf.Clamp01(localT / 0.003f);
                    float env = attack * Mathf.Exp(-localT * decays[n]);

                    float fundamental = TriangleWave(mainPhases[n]) * 0.62f + SineWave(mainPhases[n]) * 0.24f;
                    float sparkle = SquareWave(shimmerPhases[n], 0.125f) * 0.14f * Mathf.Exp(-localT * 24f);
                    sum += (fundamental + sparkle) * env;
                }

                float sample = sum * 0.48f * EdgeEnvelope(i, count, 32, 480);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_GemChime", data);
        }

        private static AudioClip SynthesizePlace()
        {
            const float duration = 0.105f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            float clickPhase = 0f;
            float thudPhase = 0f;
            float lockPhase = 0f;
            uint rng = 0x7712CAFEu;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;

                // Initial crisp mechanical latch click (0..22ms)
                float clickFreq = Mathf.Lerp(880f, 440f, Mathf.Clamp01(t / 0.020f));
                clickPhase += clickFreq / SampleRate;
                float clickEnv = t < 0.024f ? Mathf.Exp(-t * 130f) : 0f;
                float click = (SquareWave(clickPhase, 0.30f) * 0.70f + NextNoise(ref rng) * 0.30f) * clickEnv * 0.48f;

                // Solid tile seat thud (starts at 10ms)
                float thudT = t - 0.010f;
                float thud = 0f;
                if (thudT >= 0f)
                {
                    float thudFreq = Mathf.Lerp(170f, 56f, Mathf.Clamp01(thudT / 0.065f));
                    thudPhase += thudFreq / SampleRate;
                    lockPhase += 240f / SampleRate;

                    float thudEnv = Mathf.Clamp01(thudT / 0.002f) * Mathf.Exp(-thudT * 32f);
                    float lockEnv = Mathf.Clamp01(thudT / 0.002f) * Mathf.Exp(-thudT * 52f);
                    thud = TriangleWave(thudPhase) * thudEnv * 0.78f +
                           SquareWave(lockPhase, 0.50f) * lockEnv * 0.22f;
                }

                float sample = (click + thud) * EdgeEnvelope(i, count, 28, 220);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_Place", data);
        }

        private static AudioClip SynthesizeRotate()
        {
            const float duration = 0.048f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            float phase = 0f;
            uint rng = 0x3399BEEFu;
            float prevNoise = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float norm = (float)i / count;

                // Short rising ratchet tick
                float freq = Mathf.Lerp(700f, 1180f, norm);
                phase += freq / SampleRate;

                float env = Mathf.Exp(-t * 72f);
                float rawNoise = NextNoise(ref rng);
                float hpNoise = rawNoise - prevNoise * 0.80f;
                prevNoise = rawNoise;

                float tick = SquareWave(phase, 0.25f) * 0.65f + hpNoise * 0.20f * Mathf.Exp(-t * 140f);
                float sample = tick * env * 0.65f * EdgeEnvelope(i, count, 24, 140);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_Rotate", data);
        }

        private static AudioClip SynthesizeUpgrade()
        {
            const float duration = 0.35f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            // Ascending 3-note chiptune fanfare: C5 -> E5 -> C6
            float[] noteFreqs = { 523.25f, 659.25f, 1046.50f };
            float[] noteStarts = { 0.000f, 0.082f, 0.164f };
            float[] noteLens = { 0.078f, 0.078f, 0.184f };

            float leadPhase = 0f;
            float bassPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                int noteIdx = -1;
                float localT = 0f;
                float noteLen = 0.1f;

                for (int n = 0; n < noteFreqs.Length; n++)
                {
                    if (t >= noteStarts[n] && t < noteStarts[n] + noteLens[n])
                    {
                        noteIdx = n;
                        localT = t - noteStarts[n];
                        noteLen = noteLens[n];
                        break;
                    }
                }

                float sample = 0f;
                if (noteIdx >= 0)
                {
                    float freq = noteFreqs[noteIdx];
                    if (noteIdx == 2 && localT > 0.035f)
                    {
                        // Subtle retro vibrato on final sustained celebratory note
                        freq *= 1f + 0.012f * Mathf.Sin((localT - 0.035f) * 2f * Mathf.PI * 14f);
                    }

                    leadPhase += freq / SampleRate;
                    bassPhase += (freq * 0.5f) / SampleRate;

                    float attack = Mathf.Clamp01(localT / 0.004f);
                    float decayRate = noteIdx == 2 ? 7.5f : 11f;
                    float release = Mathf.Clamp01((noteLen - localT) / 0.014f);
                    float env = attack * release * (0.35f + 0.65f * Mathf.Exp(-localT * decayRate));

                    float lead = SquareWave(leadPhase, 0.25f) * 0.52f;
                    float bass = TriangleWave(bassPhase) * 0.36f;
                    sample = (lead + bass) * env;
                }

                sample *= EdgeEnvelope(i, count, 32, 320);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_Upgrade", data);
        }

        private static AudioClip SynthesizeCraft()
        {
            const float duration = 0.185f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            // Bright double-beep: F5 then A5
            float[] noteFreqs = { 698.46f, 880.00f };
            float[] noteStarts = { 0.000f, 0.082f };
            float[] noteLens = { 0.064f, 0.098f };

            float leadPhase = 0f;
            float harmonicPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float sample = 0f;

                for (int n = 0; n < noteFreqs.Length; n++)
                {
                    if (t >= noteStarts[n] && t < noteStarts[n] + noteLens[n])
                    {
                        float localT = t - noteStarts[n];
                        float noteLen = noteLens[n];
                        float freq = noteFreqs[n];

                        leadPhase += freq / SampleRate;
                        harmonicPhase += (freq * 1.5f) / SampleRate;

                        float attack = Mathf.Clamp01(localT / 0.003f);
                        float release = Mathf.Clamp01((noteLen - localT) / 0.012f);
                        float env = attack * release * (0.45f + 0.55f * Mathf.Exp(-localT * 14f));

                        float tone = SquareWave(leadPhase, 0.25f) * 0.55f +
                                     TriangleWave(harmonicPhase) * 0.22f;
                        sample = tone * env;
                        break;
                    }
                }

                sample *= EdgeEnvelope(i, count, 28, 220);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_Craft", data);
        }

        private static AudioClip SynthesizeMilestone()
        {
            const float duration = 0.70f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            // Epic 5-note victory chord arpeggio: C5, E5, G5, B5, C6 (overlapping sustained voices)
            float[] freqs = { 523.25f, 659.25f, 783.99f, 987.77f, 1046.50f };
            float[] starts = { 0.000f, 0.080f, 0.160f, 0.240f, 0.320f };
            float[] decays = { 6.5f, 6.2f, 5.8f, 5.5f, 3.8f };
            float[] gains = { 0.24f, 0.24f, 0.25f, 0.25f, 0.36f };

            float[] leadPhases = new float[freqs.Length];
            float[] bassPhases = new float[freqs.Length];
            float shimmerPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float sum = 0f;

                for (int n = 0; n < freqs.Length; n++)
                {
                    float localT = t - starts[n];
                    if (localT < 0f)
                    {
                        continue;
                    }

                    float freq = freqs[n];
                    if (n == 4 && localT > 0.05f)
                    {
                        freq *= 1f + 0.009f * Mathf.Sin((localT - 0.05f) * 2f * Mathf.PI * 11f);
                    }

                    leadPhases[n] += freq / SampleRate;
                    bassPhases[n] += (freq * 0.5f) / SampleRate;

                    float attack = Mathf.Clamp01(localT / 0.005f);
                    float env = attack * Mathf.Exp(-localT * decays[n]);

                    float voice = SquareWave(leadPhases[n], 0.25f) * 0.58f +
                                  TriangleWave(bassPhases[n]) * 0.42f;
                    sum += voice * env * gains[n];
                }

                // Bright top-octave E6 shimmer when the final C6 hits
                float shimmerT = t - 0.320f;
                if (shimmerT >= 0f)
                {
                    shimmerPhase += 1318.51f / SampleRate;
                    float sEnv = Mathf.Clamp01(shimmerT / 0.008f) * Mathf.Exp(-shimmerT * 5.2f);
                    sum += TriangleWave(shimmerPhase) * sEnv * 0.20f;
                }

                float sample = sum * EdgeEnvelope(i, count, 48, 1200);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_Milestone", data);
        }

        private static AudioClip SynthesizeDemolish()
        {
            const float duration = 0.21f;
            int count = Mathf.Max(1, Mathf.FloorToInt(SampleRate * duration));
            float[] data = new float[count];

            float tonePhase = 0f;
            float subPhase = 0f;
            uint rng = 0xDEAD4210u;
            float heldNoise = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float norm = (float)i / count;

                // Stepped descending 8-bit frequency drop for tactile crumble
                float step = Mathf.Floor(norm * 6f) / 6f;
                float freq = Mathf.Lerp(235f, 52f, step);
                tonePhase += freq / SampleRate;
                subPhase += (freq * 0.5f) / SampleRate;

                // Sample-and-hold crushed retro noise (updates every ~14 samples)
                if ((i % 14) == 0)
                {
                    heldNoise = NextNoise(ref rng);
                }

                float env = Mathf.Exp(-t * 14f);
                float noiseEnv = Mathf.Exp(-t * 18f);

                float body = SquareWave(tonePhase, 0.50f) * 0.42f +
                             TriangleWave(subPhase) * 0.34f;
                float crunch = heldNoise * 0.46f * noiseEnv;

                float sample = (body * env + crunch) * EdgeEnvelope(i, count, 32, 420);
                data[i] = Mathf.Clamp(sample, -0.95f, 0.95f);
            }

            return BuildClip("SFX_Demolish", data);
        }

        // --------------------------------------------------------------------
        // Waveform & Utility Helpers
        // --------------------------------------------------------------------

        private static AudioClip BuildClip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float SquareWave(float phase, float dutyCycle)
        {
            float p = phase - Mathf.Floor(phase);
            return p < dutyCycle ? 1f : -1f;
        }

        private static float TriangleWave(float phase)
        {
            float p = phase - Mathf.Floor(phase);
            return p < 0.5f ? (4f * p - 1f) : (3f - 4f * p);
        }

        private static float SineWave(float phase)
        {
            return Mathf.Sin(phase * 2f * Mathf.PI);
        }

        private static float EdgeEnvelope(int index, int totalSamples, int fadeInSamples, int fadeOutSamples)
        {
            float env = 1f;
            if (fadeInSamples > 0 && index < fadeInSamples)
            {
                env = Mathf.Min(env, (float)index / fadeInSamples);
            }

            int remaining = totalSamples - 1 - index;
            if (fadeOutSamples > 0 && remaining < fadeOutSamples)
            {
                env = Mathf.Min(env, (float)remaining / fadeOutSamples);
            }

            return Mathf.Clamp01(env);
        }

        private static float NextNoise(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return ((state & 0xFFFFu) / 32767.5f) - 1f;
        }
    }
}
