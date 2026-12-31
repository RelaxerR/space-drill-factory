using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    [System.Serializable]
    public sealed class FactoryClips
    {
        public AudioClip Start, Loop, Stop;
        public AudioClip Payment, Complete, Refund, Sale, Receive, Release;
        public AudioClip Crack, Pickup, Drop;
    }

    // Each cue has a fixed voice budget. Catch-up ticks and simultaneous deliveries
    // must not turn one audible transfer into a pile of identical transients.
    public sealed class FactoryAudio
    {
        sealed class Cue
        {
            readonly AudioSource[] voices;
            readonly float volume;
            readonly double interval;
            double nextTime;
            int nextVoice;

            public Cue(Transform parent, AudioClip clip, float volume, int count = 1)
            {
                this.volume = volume;
                voices = new AudioSource[count];
                interval = clip.length / count;
                var node = new GameObject(clip.name);
                node.transform.SetParent(parent, false);
                for (int i = 0; i < count; i++)
                {
                    var source = node.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.clip = clip;
                    source.spatialBlend = 0;
                    source.volume = 0f;
                    voices[i] = source;
                }
            }

            public void Play(float gain = 1)
            {
                double now = AudioSettings.dspTime;
                if (gain <= 0 || now < nextTime) return;
                var source = voices[nextVoice];
                source.volume = volume * gain;
                source.Play();
                nextTime = now + interval - .01;
                nextVoice = (nextVoice + 1) % voices.Length;
            }

            public void SetPaused(bool value)
            {
                foreach (var voice in voices)
                {
                    if (!voice) continue;
                    if (value) voice.Pause();
                    else voice.UnPause();
                }
            }
        }

        readonly Cue payment, complete, sale, refund, receive, release, crack, pickup, drop;
        readonly Transform player;
        readonly Transform[] bores;
        readonly EquipmentView equipment;
        float crackGain;
        long lastSaleTick = -1;
        bool paused;

        public FactoryAudio(Transform host, FactoryClips clips, Transform player, EquipmentView equipment,
            Transform[] bores)
        {
            this.player = player;
            this.equipment = equipment;
            this.bores = bores;
            var parent = new GameObject("FactoryAudio").transform;
            parent.SetParent(host, false);
            payment = new Cue(parent, clips.Payment, .55f);
            complete = new Cue(parent, clips.Complete, .76f, 2);
            sale = new Cue(parent, clips.Sale, .62f, 2);
            refund = new Cue(parent, clips.Refund, .72f);
            receive = new Cue(parent, clips.Receive, .58f);
            release = new Cue(parent, clips.Release, .58f);
            crack = new Cue(parent, clips.Crack, .68f);
            pickup = new Cue(parent, clips.Pickup, .78f, 2);
            drop = new Cue(parent, clips.Drop, .64f);
        }

        float Gain(Transform origin) =>
            origin ? Mathf.InverseLerp(15f, 2f, Vector3.Distance(player.position, origin.position)) : 0;

        public void Notify(GameEvent change)
        {
            if (paused) return;
            switch (change.Kind)
            {
                case GameEventKind.IceIssued:
                    crackGain = Mathf.Max(crackGain, Gain(bores[change.BoreId]));
                    break;
                case GameEventKind.IcePickedUp: pickup.Play(); break;
                case GameEventKind.PaymentTick: payment.Play(); break;
                case GameEventKind.PurchaseComplete: complete.Play(); break;
                case GameEventKind.DrillRefund: refund.Play(); break;
                case GameEventKind.CargoSold:
                    if (lastSaleTick == change.Tick) break;
                    lastSaleTick = change.Tick;
                    drop.Play();
                    sale.Play();
                    break;
                case GameEventKind.RelaySold: sale.Play(); break;
                case GameEventKind.CargoReceive:
                case GameEventKind.CargoRelease:
                    var cue = change.Kind == GameEventKind.CargoReceive ? receive : release;
                    cue.Play(Gain(equipment.Slot(change.RelayIndex)));
                    break;
            }
        }

        // Resolve all simulation ticks in the frame before spending the single crack voice.
        public void Flush()
        {
            if (crackGain > 0) crack.Play(crackGain);
            crackGain = 0;
        }

        public void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            crackGain = 0;
            payment.SetPaused(value);
            complete.SetPaused(value);
            sale.SetPaused(value);
            refund.SetPaused(value);
            receive.SetPaused(value);
            release.SetPaused(value);
            crack.SetPaused(value);
            pickup.SetPaused(value);
            drop.SetPaused(value);
        }
    }
}
