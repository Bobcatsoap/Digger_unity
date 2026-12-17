using System;
using UnityEngine;

namespace DiggerPC
{
    internal sealed class YardAudio
    {
        readonly AudioSource engine, hydraulic;
        public YardAudio(Transform home)
        {
            engine=Loop(home,"320 / diesel",false);
            engine.spatialBlend=.24f;
            hydraulic=Loop(home,"320 / implement pump",true);
            hydraulic.spatialBlend=.19f;
        }

        public void Step(float dt,float left,float right,float demand,bool cab,bool mute)
        {
            float travel=Mathf.Clamp01((Mathf.Abs(left)+Mathf.Abs(right))*.36f);
            float target=mute?0:.24f+.16f*travel+.11f*demand+(cab?.027f:0);
            engine.volume=Mathf.MoveTowards(engine.volume,target,dt*.81f);
            engine.pitch=Mathf.Lerp(engine.pitch,1+travel*.22f+demand*.19f,dt*3.5f);
            hydraulic.volume=Mathf.MoveTowards(hydraulic.volume,mute?0:demand*.105f,dt*.67f);
            hydraulic.pitch=Mathf.Lerp(hydraulic.pitch,.89f+demand*.23f,dt*3);
        }

        static AudioSource Loop(Transform home,string label,bool pump)
        {
            const int hz=24000;
            var node=MachineRig.Node(label,home);
            node.localPosition=new Vector3(0,1.58f,-1.5f);
            var audio=node.gameObject.AddComponent<AudioSource>();
            audio.clip=AudioClip.Create(label,hz*2,1,hz,false);
            var a=new float[hz*2];
            var noise=new System.Random(pump?7321:320);
            float smooth=0;
            for(int i=0;i<a.Length;i++)
            {
                float t=2*Mathf.PI*i/hz;
                smooth=smooth*.91f+(float)(noise.NextDouble()-.5)*.19f;
                if(pump)
                {
                    a[i]=.14f*Mathf.Sin(t*162f)+.072f*Mathf.Sin(t*324f+.31f*Mathf.Sin(t*9f))
                        +.05f*Mathf.Sin(t*482f)+.29f*smooth;
                }
                else
                {
                    float firing=.69f+.31f*Mathf.Cos(t*23f);
                    a[i]=firing*(.26f*Mathf.Sin(t*46f)+.14f*Mathf.Sin(t*92f+.28f*Mathf.Sin(t*2.5f))
                       +.11f*Mathf.Sin(t*138f)+.048f*Mathf.Sin(t*276f)+.026f*Mathf.Sin(t*414f))+.16f*smooth;
                }
            }
            const int border=160;
            for(int i=0;i<border;i++){float mix=Mathf.SmoothStep(0,1,(float)i/border);a[i]*=mix;a[a.Length-1-i]*=mix;}
            audio.clip.SetData(a,0);audio.priority=pump?143:117;audio.volume=0;
            audio.loop=true;audio.playOnAwake=false;audio.minDistance=2;audio.maxDistance=24;
            audio.rolloffMode=AudioRolloffMode.Logarithmic;audio.Play();
            return audio;
        }
    }
}
