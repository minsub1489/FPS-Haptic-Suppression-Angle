using System;
using UnityEngine;

namespace GCCD.Dts
{
    internal sealed class ZombieAudio
    {
        internal sealed class Clips : IDisposable
        {
            public readonly AudioClip Growl = Load("approach-growl");
            public readonly AudioClip Step = Load("concrete-step");
            public readonly AudioClip BulletHit = Load("bullet-hit");
            public readonly AudioClip Death = Load("death-voice");
            public readonly AudioClip Fall = Load("body-fall");
            public readonly AudioClip Attack = CreateAttackClip();

            public void Dispose()
            {
                if (Attack) UnityEngine.Object.Destroy(Attack);
            }

            static AudioClip Load(string name)
            {
                var clip = Resources.Load<AudioClip>("Defense/Audio/Zombie/" + name);
                if (!clip) throw new InvalidOperationException($"Zombie audio is missing: {name}");
                return clip;
            }

            static AudioClip CreateAttackClip()
            {
                const int sampleRate = 48000;
                const float duration = .28f;
                int count = (int)(sampleRate * duration);
                var samples = new float[count];
                double phase = 0;
                uint noise = 0x5f3759df;
                float peak = 0;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (float)sampleRate;
                    float progress = i / (float)count;
                    float freq = Mathf.Lerp(360f, 115f, Mathf.Sqrt(progress));
                    phase += 2 * Math.PI * freq / sampleRate;
                    noise = noise * 1664525u + 1013904223u;
                    float white = ((noise >> 8) & 0xFFFF) / 32767.5f - 1f;
                    float tone = Mathf.Sin((float)phase) + .45f * Mathf.Sin((float)(phase * 2.0));
                    float env = Mathf.SmoothStep(0, 1, Mathf.Min(1f, t / .012f)) * Mathf.Exp(-progress * 4.2f)
                        * (1f - Mathf.SmoothStep(.82f, 1f, progress));
                    float value = (tone * .55f + white * .45f * Mathf.Exp(-progress * 5.5f)) * env;
                    samples[i] = value;
                    peak = Mathf.Max(peak, Mathf.Abs(value));
                }
                if (peak > 1e-4f)
                {
                    float gain = .85f / peak;
                    for (int i = 0; i < count; i++) samples[i] *= gain;
                }
                var clip = AudioClip.Create("projectile-attack", count, 1, sampleRate, false);
                clip.SetData(samples, 0);
                return clip;
            }
        }

        readonly Clips clips;
        readonly AudioSource voice, ground, attack;
        readonly float pitch, stepInterval;
        double nextGrowl, nextStep, deathVoiceAt = double.PositiveInfinity;
        bool rightStep;

        public ZombieAudio(Transform parent, Clips clips, float speed, int variation, double emergedAt)
        {
            this.clips = clips;
            voice = Source(parent, "Zombie voice", 1.35f, 112);
            ground = Source(parent, "Zombie ground audio", .12f, 142);
            attack = Source(parent, "Zombie attack audio", 1.35f, 96);
            pitch = .91f + (variation % 7) * .025f;
            stepInterval = Mathf.Clamp(1.26f / speed, .23f, .65f);
            nextStep = emergedAt;
            nextGrowl = emergedAt + (variation % 5) * .035;
            rightStep = variation % 2 == 0;
        }

        public void Attack()
        {
            Play(attack, clips.Attack, .92f, pitch);
        }

        public void Approach(double time, bool moving)
        {
            if (moving && time >= nextStep)
            {
                Play(ground, clips.Step, rightStep ? .60f : .48f, pitch * (rightStep ? 1.04f : .95f));
                nextStep = time + stepInterval * (rightStep ? 1.08 : .92);
                rightStep = !rightStep;
            }

            if (time < nextGrowl) return;
            Play(voice, clips.Growl, .68f, pitch);
            nextGrowl = time + 1.9 + (pitch - .91f) * 3;
        }

        public void Hit(double time)
        {
            ground.Stop();
            attack.Stop();
            voice.transform.localPosition = new Vector3(0, .96f, 0);
            Play(voice, clips.BulletHit, .96f, 1);
            deathVoiceAt = time + clips.BulletHit.length;
        }

        public void Fall(double time, bool justLanded, Vector3 headPosition, float groundHeight)
        {
            if (justLanded)
            {
                Vector3 contact = Vector3.Lerp(ground.transform.position, headPosition, .65f);
                contact.y = groundHeight + .12f;
                ground.transform.position = contact;
                Play(ground, clips.Fall, .93f, pitch);
            }

            if (time < deathVoiceAt) return;
            deathVoiceAt = double.PositiveInfinity;
            voice.transform.position = headPosition;
            Play(voice, clips.Death, .88f, pitch);
        }

        public void SetPaused(bool paused)
        {
            if (paused)
            {
                voice.Pause();
                ground.Pause();
                attack.Pause();
            }
            else
            {
                voice.UnPause();
                ground.UnPause();
                attack.UnPause();
            }
        }

        static AudioSource Source(Transform parent, string name, float height, int priority)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = Vector3.up * height;
            var source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1;
            source.dopplerLevel = 0;
            source.minDistance = 1.5f;
            source.maxDistance = 42f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.priority = priority;
            return source;
        }

        static void Play(AudioSource source, AudioClip clip, float volume, float pitch)
        {
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.Play();
        }
    }
}
