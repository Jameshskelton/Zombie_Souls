using System;
using UnityEngine;

namespace LastBlock
{
    public enum ImpactCue { Fist, Wood, Steel, Swing, Miss, Breath, Block }

    // Short original foley synthesized once when the lab opens. Independent
    // noise state keeps sound variation out of the gameplay RNG.
    internal sealed class ImpactAudio
    {
        readonly AudioClip[] clips=new AudioClip[7];
        readonly AudioSource effects,breathing;
        public bool Breathing { get; private set; }

        public ImpactAudio(GameObject host)
        {
            effects=host.AddComponent<AudioSource>();
            breathing=host.AddComponent<AudioSource>();
            effects.playOnAwake=breathing.playOnAwake=false;
            for (int i=0;i<clips.Length;i++)
            {
                var cue=(ImpactCue)i;
                var samples=Synthesize(cue);
                var clip=AudioClip.Create(cue.ToString(),samples.Length,1,24000,false);
                clip.SetData(samples,0);
                clips[i]=clip;
            }
            breathing.clip=clips[(int)ImpactCue.Breath];
            breathing.loop=true;
            breathing.volume=.32f;
        }

        static float[] Synthesize(ImpactCue cue)
        {
            const int rate=24000;
            float length=cue switch { ImpactCue.Breath=>1.36f,ImpactCue.Miss=>.31f,
                ImpactCue.Swing=>.16f,ImpactCue.Steel=>.34f,_=>.22f };
            var samples=new float[(int)(rate*length)];
            var rng=new System.Random(132+(int)cue);
            float low=0,mid=0;
            for (int i=0;i<samples.Length;i++)
            {
                float t=(float)i/rate,u=t/length;
                float noise=(float)rng.NextDouble()*2-1;
                low+=.055f*(noise-low);
                mid+=(.27f+.13f*MathF.Sin(u*6))*(noise-mid);
                float air=mid-low;
                float thump=MathF.Sin(6.283f*(82+73*MathF.Exp(-22*t))*t)*MathF.Exp(-24*t);
                float transient=noise*MathF.Exp(-96*t);
                float envelope=MathF.Sin(MathF.PI*u);
                float sample=cue switch
                {
                    ImpactCue.Breath=>air*(.58f-.36f*MathF.Sin(6.28f*u))*MathF.Abs(MathF.Sin(6.28f*u)),
                    ImpactCue.Swing=>air*envelope*envelope*.63f,
                    ImpactCue.Miss=>low*envelope*(1-u)*1.6f,
                    ImpactCue.Wood=>.48f*thump+.36f*transient+.33f*MathF.Sin(2470*t)*MathF.Exp(-27*t),
                    ImpactCue.Steel=>.35f*thump+.42f*transient+(.16f*MathF.Sin(8960*t)+.10f*MathF.Sin(15220*t))*MathF.Exp(-13*t),
                    ImpactCue.Block=>(.6f*noise+.36f*MathF.Sin(3200*t))*MathF.Exp(-32*t),
                    _=>.75f*thump+.29f*transient+.45f*mid*MathF.Exp(-28*t)
                };
                samples[i]=Math.Clamp(sample,-1,1)*MathF.Min(1,t*1800)*MathF.Min(1,(length-t)*180);
            }
            return samples;
        }

        public void Play(ImpactCue cue,bool heavy)
        {
            if (effects && effects.isActiveAndEnabled) effects.PlayOneShot(clips[(int)cue],heavy ? .94f:.69f);
        }

        public void Breathe(bool on)
        {
            if (Breathing==on) return;
            Breathing=on;
            if (on) breathing.Play(); else breathing.Stop();
        }

        public void Pause(bool paused)
        {
            if (paused) { effects.Pause(); breathing.Pause(); }
            else { effects.UnPause(); breathing.UnPause(); }
        }

        public void Reset()
        {
            effects.Stop();
            Breathe(false);
        }

        public void Dispose()
        {
            foreach (var clip in clips) if (clip) UnityEngine.Object.Destroy(clip);
        }
    }
}
