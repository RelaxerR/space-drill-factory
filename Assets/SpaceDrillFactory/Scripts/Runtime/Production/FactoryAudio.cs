using SpaceDrill.Core;
using UnityEngine;

namespace SpaceDrill.Runtime
{
    [System.Serializable]
    public sealed class FactoryClips
    {
        public AudioClip Start, Loop, Stop;
        public AudioClip Payment, Complete, Refund, Sale, Receive, Release;
    }

    // Each cue has a fixed voice budget. Catch-up ticks and simultaneous deliveries
    // must not turn one audible transfer into a pile of identical transients.
    sealed class FactoryAudio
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

        readonly Cue payment, complete, sale, refund, receive, release;
        readonly Transform player;
        readonly EquipmentView equipment;
        bool paused;

        public FactoryAudio(Transform host, FactoryClips clips, Transform player, EquipmentView equipment)
        {
            this.player = player;
            this.equipment = equipment;
            var parent = new GameObject("FactoryAudio").transform;
            parent.SetParent(host, false);
            payment = new Cue(parent, clips.Payment, .55f);
            complete = new Cue(parent, clips.Complete, .76f, 2);
            sale = new Cue(parent, clips.Sale, .62f, 2);
            refund = new Cue(parent, clips.Refund, .72f);
            receive = new Cue(parent, clips.Receive, .58f);
            release = new Cue(parent, clips.Release, .58f);
        }

        public void Notify(GameEvent change)
        {
            switch (change.Kind)
            {
                case GameEventKind.PaymentTick: payment.Play(); break;
                case GameEventKind.PurchaseComplete: complete.Play(); break;
                case GameEventKind.DrillRefund: refund.Play(); break;
                case GameEventKind.CargoSold:
                case GameEventKind.RelaySold: sale.Play(); break;
                case GameEventKind.CargoReceive:
                case GameEventKind.CargoRelease:
                    var cue = change.Kind == GameEventKind.CargoReceive ? receive : release;
                    float distance = Vector3.Distance(player.position, equipment.Slot(change.RelayIndex).position);
                    cue.Play(Mathf.InverseLerp(15f, 2f, distance));
                    break;
            }
        }

        public void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;
            payment.SetPaused(value);
            complete.SetPaused(value);
            sale.SetPaused(value);
            refund.SetPaused(value);
            receive.SetPaused(value);
            release.SetPaused(value);
        }
    }
}
