using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    public sealed class DrillMotorAudio
    {
        const float Range = 15f;
        const float MaxGain = .45f;
        const float FadeSeconds = .02f;

        // Mix relative to the scientist, independently of camera height and overview zoom.
        readonly Voice[] voices;
        readonly long[] running = new long[BoreRing.Count];
        readonly bool[] started = new bool[BoreRing.Count];
        readonly float[] gain = new float[BoreRing.Count];
        bool suspended;

        public DrillMotorAudio(Transform host, AudioClip start, AudioClip loop, AudioClip stop)
        {
            voices = new[] { new Voice(host, start, loop, stop), new Voice(host, start, loop, stop) };
        }

        public void Render(WorldState state, Transform[] bores, Transform player, float speedFactor, bool paused)
        {
            if (suspended != paused)
            {
                suspended = paused;
                foreach (var voice in voices) voice.Pause(paused);
            }
            if (paused) return;

            int first = -1, second = -1;
            Vector3 listener = player.position;
            for (int i = 0; i < state.Bores.Count; ++i)
            {
                var bore = state.Bores[i];
                long id = state.Shop.Get(PurchaseKind.Drill, i).Id;
                if (id != 0 && (bore.Complete || bore.Blocked)) id = 0;
                started[i] = id != 0 && id != running[i];
                running[i] = id;
                if (id == 0) continue;

                float distance = Vector3.Distance(bores[i].position, listener);
                gain[i] = MaxGain * Mathf.SmoothStep(1f, 0f, distance / Range);
                if (gain[i] <= 0) continue;
                if (first < 0 || gain[i] > gain[first])
                {
                    second = first;
                    first = i;
                }
                else if (second < 0 || gain[i] > gain[second]) second = i;
            }

            float pitch = Mathf.Clamp(speedFactor, .5f, 2f);
            foreach (var voice in voices)
            {
                int i = voice.Index;
                if (i < 0) continue;
                bool selected = i == first || i == second;
                voice.Update(selected ? gain[i] : 0f, pitch, running[i] == 0);
            }
            Assign(first, pitch);
            Assign(second, pitch);
        }

        void Assign(int index, float pitch)
        {
            if (index < 0 || voices[0].Index == index || voices[1].Index == index) return;
            foreach (var voice in voices)
                if (voice.Index < 0)
                {
                    voice.Begin(index, pitch, started[index], gain[index]);
                    return;
                }
        }

        public void Cleanup()
        {
            foreach (var voice in voices) voice.Dispose();
        }

        sealed class Voice
        {
            readonly AudioSource start, loop, stop;
            double loopAt;
            float releaseGain;
            public int Index { get; private set; } = -1;

            public Voice(Transform host, AudioClip intro, AudioClip motor, AudioClip tail)
            {
                var node = new GameObject("Drill motor");
                node.transform.SetParent(host, false);
                start = Source(intro);
                loop = Source(motor);
                loop.loop = true;
                stop = Source(tail);

                AudioSource Source(AudioClip clip)
                {
                    var source = node.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                    source.clip = clip;
                    return source;
                }
            }

            public void Begin(int index, float pitch, bool starting, float volume)
            {
                Index = index;
                releaseGain = 0;
                start.pitch = loop.pitch = pitch;
                start.volume = loop.volume = starting ? volume : 0f;
                // Only a real start gets the run-up. Walking into range fades in the existing motor.
                loopAt = AudioSettings.dspTime + .03;
                if (starting)
                {
                    start.PlayScheduled(loopAt);
                    loopAt += start.clip.samples / ((double)start.clip.frequency * pitch);
                }
                loop.PlayScheduled(loopAt);
            }

            public void Update(float target, float pitch, bool ended)
            {
                if (ended && releaseGain == 0 && loop.volume > 0)
                {
                    releaseGain = loop.volume;
                    stop.pitch = loop.pitch;
                    stop.volume = 0;
                    stop.Play();
                }

                float dt = Time.unscaledDeltaTime;
                // Keep the scheduled join sample-aligned until the intro has finished.
                if (AudioSettings.dspTime >= loopAt)
                    loop.pitch = Mathf.MoveTowards(loop.pitch, pitch, dt * 2f);
                float rate = releaseGain > 0 ? releaseGain / FadeSeconds : MaxGain / .08f;
                float volume = Mathf.MoveTowards(loop.volume, releaseGain > 0 ? 0 : target, dt * rate);
                start.volume = loop.volume = volume;
                if (releaseGain > 0) stop.volume = releaseGain - volume;
                if (volume > 0 || (target > 0 && releaseGain == 0)) return;
                start.Stop();
                loop.Stop();
                Index = -1;
            }

            public void Pause(bool paused)
            {
                if (paused)
                {
                    // A scheduled loop can otherwise begin while the overview is open.
                    if (Index >= 0 && AudioSettings.dspTime < loopAt)
                    {
                        start.Stop();
                        loop.Stop();
                        Index = -1;
                    }
                    loop.Pause();
                    stop.Pause();
                }
                else
                {
                    loop.UnPause();
                    stop.UnPause();
                }
            }

            public void Dispose()
            {
                if (!loop) return;
                start.Stop();
                loop.Stop();
                stop.Stop();
                Object.Destroy(loop.gameObject);
            }
        }
    }
}
