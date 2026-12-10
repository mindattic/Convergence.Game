using System.Collections.Generic;
using Convergence.Core.Content;
using UnityEngine;

namespace Convergence.App
{
    /// <summary>Music + SFX by key. Every battle event maps to a cue (bible §12.0: every event gets a sound).</summary>
    public sealed class Audio : MonoBehaviour
    {
        private AudioSource music, oldMusic; // music = the current track; oldMusic = the one fading out
        private readonly List<AudioSource> sfx = new List<AudioSource>();
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private string currentTrack;
        public string CurrentTrack => currentTrack;
        /// <summary>Recent cues (for automation checks that every event is voiced).</summary>
        public readonly List<string> CueLog = new List<string>();
        private float musicVolume = 0.6f, sfxVolume = 0.7f;
        private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();

        public static Audio Create(Transform parent)
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<Audio>();
            a.music = go.AddComponent<AudioSource>();
            a.music.loop = true;
            a.music.playOnAwake = false;
            a.oldMusic = go.AddComponent<AudioSource>();
            a.oldMusic.loop = true;
            a.oldMusic.playOnAwake = false;
            for (int i = 0; i < 10; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                a.sfx.Add(s);
            }
            a.travel = go.AddComponent<AudioSource>();
            a.travel.loop = true;
            a.travel.playOnAwake = false;
            a.StartCoroutine(a.PreloadMusic());
            return a;
        }

        /// <summary>GG-T741: loads every music track asynchronously at boot, one per frame, so a battle mount hits the
        /// cache instead of a synchronous Resources.Load of resources.assets (that read crashed the player natively when
        /// the data file was replaced under it). Clip() still falls back to a direct load for a track not yet cached.</summary>
        private System.Collections.IEnumerator PreloadMusic()
        {
            var all = Resources.LoadAll<AudioClip>("Audio/Music");
            foreach (var c in all)
            {
                if (c != null) clips.TryAdd("Audio/Music/" + c.name, c);
                yield return null;
            }
        }

        private float master = 1f;
        private bool muteWhenUnfocused, focused = true;

        public void Apply(Convergence.Meta.SettingsSave s)
        {
            master = Mathf.Clamp01(s.MasterVolume);
            muteWhenUnfocused = s.MuteWhenUnfocused;
            musicVolume = s.MuteMusic ? 0f : s.MusicVolume;
            sfxVolume = s.MuteSfx ? 0f : s.SfxVolume;
            FadeMusic();
            FadeTravel();
        }

        /// <summary>Settings → Sound (GG-T1221): master volume over music and SFX, zero while unfocused if the player asked.</summary>
        private float Gain => muteWhenUnfocused && !focused ? 0f : master;

        private void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            FadeMusic();
            FadeTravel();
        }

        // ── Ducking (POL-F3): music dips under cut-ins, fanfares and dialogue, then comes back ──
        public const float DuckDb = -8f;
        private float duck = 1f, duckUntil;

        /// <summary>Holds the music ducked for at least <paramref name="seconds"/> from now. Time-boxed rather than
        /// push/pop so a stopped coroutine can never leave the music stuck quiet.</summary>
        public void DuckFor(float seconds) => duckUntil = Mathf.Max(duckUntil, Time.unscaledTime + seconds);

        public bool Ducked => Time.unscaledTime < duckUntil;

        private void Update()
        {
            float target = Ducked ? Mathf.Pow(10f, DuckDb / 20f) : 1f;
            if (!Mathf.Approximately(duck, target))
            {
                // Into the duck over Timing.Standard, back out over Timing.Dramatic (eased in dB, so it sounds even).
                float span = Ducked ? Timing.Standard : Timing.Dramatic;
                float db = 20f * Mathf.Log10(Mathf.Max(duck, 1e-4f)), goal = 20f * Mathf.Log10(target);
                db = Mathf.MoveTowards(db, goal, Mathf.Abs(DuckDb) * Time.unscaledDeltaTime / span);
                duck = Mathf.Pow(10f, db / 20f);
            }
            FadeMusic();
            FadeTravel();
        }

        private AudioClip Clip(string path)
        {
            if (clips.TryGetValue(path, out var c)) return c;
            c = Resources.Load<AudioClip>(path);
            if (c != null) clips[path] = c; // a failed load is retried next time, never cached as a permanent null
            return c;
        }

        // ── Crossfades (GG-T460): two music sources; the new track fades in while the old one fades out ──
        /// <summary>Seconds a track change takes (unscaled time, so it runs through pauses and slow-mo).</summary>
        public const float CrossfadeSeconds = Timing.Cinematic;
        private float musicGain, oldGain;

        /// <summary>Changes the music with a crossfade; null fades it out. Switching back to the track still fading
        /// out turns it around in place instead of restarting it.</summary>
        public void Music(string track)
        {
            if (track == currentTrack) return;
            currentTrack = track;
            var c = track == null ? null : Clip("Audio/Music/" + track);
            if (c != null && oldMusic.isPlaying && oldMusic.clip == c)
            {
                (music, oldMusic) = (oldMusic, music);
                (musicGain, oldGain) = (oldGain, musicGain);
                return;
            }
            // The outgoing track fades from wherever it is; one already fading out (a third quick change) is cut.
            if (music.isPlaying)
            {
                oldMusic.Stop();
                (music, oldMusic) = (oldMusic, music);
                oldGain = musicGain;
            }
            musicGain = 0f;
            music.Stop();
            if (c == null) { music.clip = null; return; }
            music.clip = c;
            music.volume = 0f;
            music.Play();
        }

        /// <summary>Moves the two music sources' fade gains along and applies volume × duck × gain.</summary>
        private void FadeMusic()
        {
            if (music == null) return;
            float step = Time.unscaledDeltaTime / CrossfadeSeconds;
            if (music.clip != null) musicGain = Mathf.MoveTowards(musicGain, 1f, step);
            if (oldMusic.isPlaying)
            {
                oldGain = Mathf.MoveTowards(oldGain, 0f, step);
                if (oldGain <= 0f) oldMusic.Stop();
            }
            // Equal-power-ish curve: a linear gain ramp dips in the middle, the square root keeps loudness even.
            music.volume = musicVolume * Gain * duck * Mathf.Sqrt(musicGain);
            oldMusic.volume = musicVolume * Gain * duck * Mathf.Sqrt(oldGain);
        }

        // ── Caravan travel bed (GG-T2470): one looping source behind the hub while the party is on the road ──
        /// <summary>The travel bed's cue key. Its file is <c>Resources/Audio/Sfx/camp-travel-00.ogg</c> (mono, 44.1 kHz,
        /// a seamless loop). Not played through <see cref="Sfx"/>: it loops on its own source.</summary>
        public const string TravelCue = "camp.travel";
        /// <summary>The bed sits well under the cues and the music: this is its level at full fade, before the SFX
        /// volume setting.</summary>
        public const float TravelLevel = 0.35f;
        /// <summary>Seconds the bed takes to fade in or out (unscaled time).</summary>
        public const float TravelFadeSeconds = Timing.Cinematic;
        private AudioSource travel;
        private AudioClip travelPlaceholder;
        private float travelGain;
        private bool travelOn;

        /// <summary>True while the travel bed is asked for (it may still be fading in).</summary>
        public bool TravelLoopOn => travelOn;

        /// <summary>Turns the caravan travel bed on or off. It always fades (no hard start or stop) and is safe to call
        /// every frame or every rebuild: asking for the state it is already in does nothing, and turning it back on while
        /// it fades out turns it around in place. Plays the <see cref="TravelCue"/> file when it exists; until then a
        /// PLACEHOLDER loop synthesized at runtime (<see cref="TravelPlaceholder"/>), which the real file replaces
        /// with no code change.</summary>
        public void TravelLoop(bool on)
        {
            travelOn = on;
            if (!on || travel == null || travel.isPlaying) return;
            var c = Clip("Audio/Sfx/" + FileOf(TravelCue));
            if (c == null) c = travelPlaceholder != null ? travelPlaceholder : travelPlaceholder = TravelPlaceholder.Make();
            if (c == null) return;
            travelGain = 0f;
            travel.clip = c;
            travel.volume = 0f;
            travel.Play();
        }

        /// <summary>Moves the travel bed's fade gain along and applies SFX volume × duck × gain, so the SFX setting, the
        /// master and focus mute, and the cut-in and dialogue duck all reach it. Stops the source once it has faded out.</summary>
        private void FadeTravel()
        {
            if (travel == null || !travel.isPlaying) return;
            travelGain = Mathf.MoveTowards(travelGain, travelOn ? 1f : 0f, Time.unscaledDeltaTime / TravelFadeSeconds);
            if (!travelOn && travelGain <= 0f) { travel.Stop(); return; }
            travel.volume = sfxVolume * Gain * duck * TravelLevel * Mathf.Sqrt(travelGain);
        }

        /// <summary>The wheel-over-a-rock cue. Its file is <c>Resources/Audio/Sfx/camp-bump-00.ogg</c> (mono, 44.1 kHz).</summary>
        public const string BumpCue = "camp.bump";
        /// <summary>The bump's level before the SFX volume setting: a little over the bed, still quiet.</summary>
        public const float BumpLevel = 0.5f;
        private AudioClip bumpPlaceholder;

        /// <summary>A wheel drops off a stone: one soft thump with a little wood creak, as a one-shot on the SFX bus
        /// (SFX volume, master and focus mute, and the duck). Call it at the moment the scrolling backdrop jolts. Silent
        /// unless the travel bed is on. Plays the <see cref="BumpCue"/> file when it exists; until then a PLACEHOLDER
        /// synthesized at runtime (<see cref="TravelPlaceholder.MakeBump"/>), which the real file replaces.</summary>
        public void TravelBump()
        {
            if (!travelOn) return;
            CueLog.Add(BumpCue);
            if (CueLog.Count > 300) CueLog.RemoveAt(0);
            float vol = sfxVolume * Gain * duck * BumpLevel;
            if (vol <= 0f) return;
            var c = Clip("Audio/Sfx/" + FileOf(BumpCue));
            if (c == null) c = bumpPlaceholder != null ? bumpPlaceholder : bumpPlaceholder = TravelPlaceholder.MakeBump();
            if (c == null) return;
            AudioSource src = null;
            foreach (var s in sfx) if (!s.isPlaying && !held.Contains(s)) { src = s; break; }
            if (src == null) return; // every source busy: a bump is never worth cutting a cue for
            src.pitch = 1f;
            src.PlayOneShot(c, vol);
        }

        /// <summary>PLACEHOLDER (GG-T2470): the caravan travel bed and its bump, synthesized because
        /// <c>Resources/Audio/Sfx/camp-travel-00.ogg</c> and <c>camp-bump-00.ogg</c> do not exist yet. Delete each maker
        /// once its file ships; <see cref="TravelLoop"/> and <see cref="TravelBump"/> already prefer the files. The bed: A 4.8 s mono 44.1 kHz loop: three animals walking out of
        /// step (two horses and a slower, lower ox), a low wheel rumble and one creak. Every part is periodic in the
        /// loop length (strides and partials divide it, tails wrap round the end, the noise filter is run in before it
        /// is kept) and the noise is seeded, so the loop point is clean and every run makes the same samples.</summary>
        private static class TravelPlaceholder
        {
            private const int Rate = 44100;
            private const float Seconds = 4.8f;

            public static AudioClip Make()
            {
                int n = Mathf.RoundToInt(Rate * Seconds);
                var data = new float[n];
                var rng = new System.Random(2470);

                // Wheel rumble: low partials with a whole number of cycles in the loop, swelling once per wheel turn...
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)n; // 0..1 across the loop
                    float turn = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 4f * t);
                    data[i] = turn * (0.10f * Mathf.Sin(2f * Mathf.PI * 202f * t)      // ~42 Hz
                                    + 0.07f * Mathf.Sin(2f * Mathf.PI * 283f * t + 1f) // ~59 Hz
                                    + 0.04f * Mathf.Sin(2f * Mathf.PI * 437f * t + 2f)); // ~91 Hz
                }
                // ...under gravel: seeded noise through a one-pole low-pass. The first pass only settles the filter, so
                // the kept pass starts from the state it ends in and the loop point has no step.
                var noise = new float[n];
                for (int i = 0; i < n; i++) noise[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
                float lp = 0f;
                const float k = 0.035f; // ~250 Hz corner
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < n; i++)
                    {
                        lp += k * (noise[i] - lp);
                        if (pass == 1) data[i] += 0.45f * lp * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * (4f * i / n) + 0.6f));
                    }

                // Hooves: a four-beat walk per animal; each stride length divides the loop, the offsets put them out of step.
                Walk(data, rng, stride: 1.2f, offset: 0.05f, pitch: 250f, level: 0.30f);
                Walk(data, rng, stride: 1.6f, offset: 0.41f, pitch: 215f, level: 0.24f);
                Walk(data, rng, stride: 2.4f, offset: 0.93f, pitch: 150f, level: 0.26f); // the ox: slower and lower

                // One axle creak per loop: a short rising squeak with a wobble.
                Creak(data, at: 3.1f, seconds: 0.42f, from: 430f, to: 560f, level: 0.05f);

                // Even out the level and leave headroom.
                float peak = 0f;
                for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
                if (peak > 0f) { float g = 0.6f / peak; for (int i = 0; i < n; i++) data[i] *= g; }

                var clip = AudioClip.Create("camp-travel-placeholder", n, 1, Rate, false);
                clip.SetData(data, 0);
                return clip;
            }

            /// <summary>The bump: a low thump that drops in pitch (the wheel landing), a duller second knock as the
            /// cart settles, a short gravel scuff and a small falling creak. About 0.45 s, fading to nothing.</summary>
            public static AudioClip MakeBump()
            {
                int n = Mathf.RoundToInt(0.45f * Rate);
                var data = new float[n];
                var rng = new System.Random(24701);
                float phase = 0f, phase2 = 0f, lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float attack = Mathf.Min(1f, t / 0.003f);
                    phase += 2f * Mathf.PI * (60f + 60f * Mathf.Exp(-t / 0.03f)) / Rate; // 120 Hz falling to 60
                    float thump = Mathf.Exp(-t / 0.06f) * Mathf.Sin(phase);
                    float t2 = t - 0.09f; // the settle
                    float knock = 0f;
                    if (t2 > 0f) { phase2 += 2f * Mathf.PI * 85f / Rate; knock = 0.45f * Mathf.Min(1f, t2 / 0.003f) * Mathf.Exp(-t2 / 0.045f) * Mathf.Sin(phase2); }
                    lp += 0.12f * ((float)(rng.NextDouble() * 2.0 - 1.0) - lp);
                    float scuff = 0.5f * Mathf.Exp(-t / 0.025f) * lp;
                    data[i] = attack * (thump + scuff) + knock;
                }
                Creak(data, at: 0.07f, seconds: 0.3f, from: 520f, to: 410f, level: 0.09f);
                float peak = 0f;
                for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
                int tail = Mathf.RoundToInt(0.03f * Rate); // the last 30 ms ramp to zero, so the end never clicks
                for (int i = 0; i < n; i++)
                    data[i] *= (peak > 0f ? 0.7f / peak : 1f) * Mathf.Min(1f, (n - 1 - i) / (float)tail);
                var clip = AudioClip.Create("camp-bump-placeholder", n, 1, Rate, false);
                clip.SetData(data, 0);
                return clip;
            }

            private static readonly float[] Beats = { 0f, 0.22f, 0.5f, 0.72f }; // footfalls within one stride

            private static void Walk(float[] data, System.Random rng, float stride, float offset, float pitch, float level)
            {
                int strides = Mathf.RoundToInt(Seconds / stride);
                for (int s = 0; s < strides; s++)
                    foreach (float beat in Beats)
                    {
                        float vary = (float)rng.NextDouble();
                        Clop(data, rng, offset + (s + beat) * stride, pitch * (0.92f + 0.16f * vary), level * (0.75f + 0.25f * vary));
                    }
            }

            /// <summary>A soft hoof fall: a damped low thud with a brief noise tick, written round the loop's end.</summary>
            private static void Clop(float[] data, System.Random rng, float at, float pitch, float level)
            {
                int n = data.Length, start = Mathf.RoundToInt(at * Rate), len = Mathf.RoundToInt(0.11f * Rate);
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)Rate;
                    float attack = Mathf.Min(1f, t / 0.002f); // 2 ms in, so the thud never clicks
                    float thud = Mathf.Exp(-t / 0.022f) * Mathf.Sin(2f * Mathf.PI * pitch * t);
                    float tick = Mathf.Exp(-t / 0.004f) * (float)(rng.NextDouble() * 2.0 - 1.0);
                    data[(start + i) % n] += level * attack * (thud + 0.25f * tick);
                }
            }

            private static void Creak(float[] data, float at, float seconds, float from, float to, float level)
            {
                int n = data.Length, start = Mathf.RoundToInt(at * Rate), len = Mathf.RoundToInt(seconds * Rate);
                float phase = 0f;
                for (int i = 0; i < len; i++)
                {
                    float u = i / (float)len;
                    float hz = Mathf.Lerp(from, to, u) * (1f + 0.02f * Mathf.Sin(2f * Mathf.PI * 11f * u));
                    phase += 2f * Mathf.PI * hz / Rate;
                    float env = Mathf.Sin(Mathf.PI * u); // in and out with no edge
                    data[(start + i) % n] += level * env * env * (Mathf.Sin(phase) + 0.4f * Mathf.Sin(2f * phase) + 0.2f * Mathf.Sin(3f * phase));
                }
            }
        }

        /// <summary>Plays a cue: a random variant of its files, with a little pitch and gain jitter. Rapid repeats of the
        /// same cue are thinned so chains don't clip into noise.</summary>
        public void Sfx(string key, float volume = 1f, float pitch = 1f)
        {
            if (string.IsNullOrEmpty(key)) return;
            key = Canonical(key);
            CueLog.Add(key);
            if (CueLog.Count > 300) CueLog.RemoveAt(0);
            float vol = sfxVolume * Gain;
            if (vol <= 0f) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(key, out var last) && now - last < 0.04f) return;
            lastPlayed[key] = now;
            var c = Clip("Audio/Sfx/" + Cue(key));
            if (c == null) return;
            AudioSource src = null;
            foreach (var s in sfx) if (!s.isPlaying && !held.Contains(s)) { src = s; break; }
            if (src == null) foreach (var s in sfx) if (!held.Contains(s)) { src = s; break; }
            if (src == null) return;
            if (src.isPlaying) src.Stop(); // a stolen source: its ringing one-shots would jump to the new pitch (GG-T2582)
            // GG-T2908: every play varies a little, so repeats of one cue never sound machine-identical: ±5% pitch on
            // top of the caller's, ±2 dB gain.
            src.pitch = pitch * Random.Range(1f - PitchJitter, 1f + PitchJitter);
            src.PlayOneShot(c, volume * vol * Mathf.Pow(10f, Random.Range(-GainJitterDb, GainJitterDb) / 20f));
        }

        /// <summary>Per-play pitch spread of <see cref="Sfx"/>, as a fraction of the caller's pitch (GG-T2908).</summary>
        public const float PitchJitter = 0.05f;
        /// <summary>Per-play gain spread of <see cref="Sfx"/>, in dB either way (GG-T2908).</summary>
        public const float GainJitterDb = 2f;

        private readonly HashSet<AudioSource> held = new HashSet<AudioSource>();

        /// <summary>
        /// Battle pause (GG-T126): freezes every sound effect still ringing from the frozen beat, mid-clip, and
        /// resumes them from the same sample on Resume. Music keeps playing, and new cues (the pause menu's own
        /// clicks) take a source that isn't held.
        /// </summary>
        public void HoldSfx(bool hold)
        {
            if (hold)
            {
                foreach (var s in sfx) if (s.isPlaying) { s.Pause(); held.Add(s); }
                return;
            }
            foreach (var s in held) if (s != null) s.UnPause();
            held.Clear();
        }

        /// <summary>Silences every sound effect still ringing (held or playing) and drops the hold set — the endless
        /// loop's between-encounter teardown (GG-T61), so nothing from the last battle bleeds into the next. The pool
        /// itself is fixed (10 sources, never grown), and music is left alone.</summary>
        public void StopSfx()
        {
            foreach (var s in sfx) if (s != null) s.Stop();
            held.Clear();
        }

        /// <summary>Number of AudioSources this service owns (the two crossfading music sources + the fixed SFX pool +
        /// the travel bed's looping source), for leak checks.</summary>
        public int SourceCount => sfx.Count + (music != null ? 1 : 0) + (oldMusic != null ? 1 : 0) + (travel != null ? 1 : 0);

        /// <summary>Pre-taxonomy cue names (POL-F1, GG-T254) → their taxonomy key, so an old name still plays.</summary>
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            ["move"] = "battle.move", ["hit"] = "battle.hit", ["crit"] = "battle.crit", ["miss"] = "battle.miss",
            ["dash"] = "battle.dash", ["slide"] = "battle.slide", ["pincer"] = "battle.pincer", ["turn"] = "battle.turn",
            ["taunt"] = "battle.taunt", ["warcry"] = "battle.warcry", ["death"] = "battle.death", ["pickup"] = "battle.pickup",
            ["orb"] = "battle.orb", ["trap"] = "battle.trap", ["shatter"] = "battle.shatter", ["clang"] = "battle.clang",
            ["whoosh"] = "battle.whoosh", ["explosion"] = "battle.explosion", ["cast"] = "battle.cast",
            ["channel"] = "battle.channel", ["heal"] = "battle.heal", ["powerup"] = "battle.powerup", ["glug"] = "battle.glug",
            ["glass"] = "battle.glass", ["victory"] = "battle.victory", ["defeat"] = "battle.defeat",
            ["crucible_enter"] = "battle.crucible_enter", ["crucible_wave"] = "battle.crucible_wave",
            ["crucible_best"] = "battle.crucible_best",
            ["fire"] = "element.fire", ["ice"] = "element.ice", ["lightning"] = "element.lightning",
            ["poison"] = "element.poison", ["magic"] = "element.arcane", ["splash"] = "element.water",
            ["debuff"] = "status.debuff", ["bubble"] = "status.bubble",
            ["quest_accept"] = "story.quest_accept", ["quest_complete"] = "story.quest_complete",
        };

        public static string Canonical(string key) => Aliases.TryGetValue(key, out var k) ? k : key;

        /// <summary>Taxonomy key → file, by the asset naming rule (GG-T561/GG-T562, <see cref="AssetNames"/>): the key's
        /// words joined by hyphens (battle.crucible_wave → battle-crucible-wave) plus a two-digit variant. Every cue is a
        /// random-pick pool (GG-T2908): it plays a random <c>&lt;stem&gt;-NN</c> that exists (see <see cref="Pick"/>),
        /// so a tools/sfx_import.py import of more variants needs no code change. The exceptions are cues that share
        /// another cue's files and typed hits (battle.hit.&lt;type&gt;), which fall back to the generic hits. Keep game
        /// code speaking in cues, not filenames.</summary>
        private string Cue(string key)
        {
            switch (key)
            {
                case "ui.back": return Pick(StemOf("ui.click"));
                case "battle.order.rally": return Pick(StemOf("battle.warcry")); // §9.2.2 (GG-T1466): the Commander's orders share files
                case "battle.order.hold": return Pick(StemOf("battle.clang"));
                case "battle.order.focus": return Pick(StemOf("battle.taunt"));
                case "battle.order.regroup": return Pick(StemOf("battle.whoosh"));
                case "battle.order.refused": return Pick(StemOf("ui.error"));
                case "battle.focus.mark": return Pick(StemOf("battle.pincer"));
                case "battle.focus.clear": return Pick(StemOf("battle.fizzle"));
                case "battle.slosh": return Pick(AssetNames.Stem("alchemist", "slosh")); // GG-T2891: the existing alchemist/slime files
                case "battle.squish": return Pick(AssetNames.Stem("slime", "squish"));
                case "battle.vomit": return Pick(AssetNames.Stem("slime", "vomit"));
                default:
                    if (key.StartsWith(HitPrefix))
                    {
                        var typed = Pool(AssetNames.Stem("battle", "hit", key.Substring(HitPrefix.Length)));
                        // GG-T556: a type with no files yet plays the generic hits, so no hit goes silent before its assets land.
                        return typed.Count == 0 ? Pick(HitStem) : typed[Random.Range(0, typed.Count)];
                    }
                    return Pick(StemOf(key));
            }
        }

        private readonly Dictionary<string, string> cueStems = new Dictionary<string, string>();

        /// <summary>A cue's own stem: <c>AssetNames.Stem(key's dot-separated words)</c>, cached.</summary>
        private string StemOf(string key)
        {
            if (!cueStems.TryGetValue(key, out var s)) cueStems[key] = s = AssetNames.Stem(key.Split('.'));
            return s;
        }

        /// <summary>battle.crucible_wave → battle-crucible-wave-00 (variant 00 unless given).</summary>
        public static string FileOf(string key, int variant = AssetNames.DefaultVariant) =>
            AssetNames.File(AssetNames.Stem(key.Split('.')), variant);

        // ── Variant pools (GG-T2908, generalised from GG-T556's typed hits): every stem's -00, -01, ... that exist ──
        private static readonly string HitStem = AssetNames.Stem("battle", "hit");
        /// <summary>Highest variant looked for per stem, exclusive (&lt;stem&gt;-00 .. -15).</summary>
        public const int MaxVariants = 16;
        /// <summary>Cue prefix for a typed hit; the types and their file names are Content/attacktypes.json.</summary>
        public const string HitPrefix = "battle.hit.";
        private readonly Dictionary<string, List<string>> pools = new Dictionary<string, List<string>>();

        /// <summary>The files of a stem's variants that exist, probed once and cached: -00 upward, stopping at the first
        /// missing number (tools/sfx_import.py writes them contiguous), at most <see cref="MaxVariants"/>.</summary>
        private List<string> Pool(string stem)
        {
            if (pools.TryGetValue(stem, out var pool)) return pool;
            pool = new List<string>();
            for (int n = 0; n < MaxVariants; n++)
            {
                var name = AssetNames.File(stem, n);
                if (Clip("Audio/Sfx/" + name) == null) break;
                pool.Add(name);
            }
            return pools[stem] = pool;
        }

        /// <summary>A random existing variant of the stem; its -00 file when none exists (that load then fails quietly).</summary>
        private string Pick(string stem)
        {
            var pool = Pool(stem);
            return pool.Count == 0 ? AssetNames.File(stem, AssetNames.DefaultVariant) : pool[Random.Range(0, pool.Count)];
        }
    }
}
