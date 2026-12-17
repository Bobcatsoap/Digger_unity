using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DiggerPC
{
    [DisallowMultipleComponent]
    public sealed class YardSimulator : MonoBehaviour
    {
        MachineRig rig;
        YardHud hud;
        YardArt art;
        YardAudio audio;
        Camera view;
        DrivePose drive;
        JointPose joints;
        int stage;
        float dwell,slew,slewSpeed,bv,sv,cv,remainder,fps;
        float orbitYaw=123f,orbitElevation=17f,orbitDistance=12.3f;
        float cabYaw=-6f,cabPitch=9f;
        bool cab,creep,brake,keys=true,mute,diag,paused,limited,fastLook=true;
        Vector3 lastCursor;
        float hudClock;
        const float FixedStep=1f/120f;
        public RigResult CurrentPose => rig==null?default:rig.Solve;
        public bool Ready=>rig!=null&&view!=null;
        public Vector3 MachinePosition=>RigConfig.Vector(drive.Position);
        public float SwingAngle=>slew;
        public Vector3 WorkTool=>rig==null?Vector3.zero:rig.ToolTarget;

        void Awake()
        {
            Application.targetFrameRate=120;
            QualitySettings.vSyncCount=0;
            if(GraphicsSettings.currentRenderPipeline==null)
            {
                var pipeline=Resources.Load<RenderPipelineAsset>("Cat320/StandalonePipeline");
                if(pipeline)GraphicsSettings.defaultRenderPipeline=pipeline;
            }
            var mesh=Resources.Load<CatGeometry>("Cat320/Machine");
            var config=Resources.Load<TextAsset>("Cat320/Rig");
            if(!mesh || !config)
            {
                Debug.LogError("CAT320: missing mesh or rig data. Reimport Assets/Resources/Cat320.",this);
                enabled=false;return;
            }
            var spec=JsonUtility.FromJson<RigConfig>(config.text);
            rig=new MachineRig(transform,spec,mesh);
            art=new YardArt(transform,rig);
            hud=new YardHud(transform);
            var c=MachineRig.Node("Operator & orbit camera",transform);
            c.tag="MainCamera";
            view=c.gameObject.AddComponent<Camera>();view.nearClipPlane=.075f;view.farClipPlane=190;
            view.clearFlags=CameraClearFlags.Skybox;view.allowHDR=true;view.allowMSAA=true;
            c.gameObject.AddComponent<AudioListener>();
            audio=new YardAudio(rig.Upper);
            hud.DiagShown(false);
            ResetMachine();
        }

        public void ResetMachine()
        {
            joints=JointPose.Park;
            drive=new DrivePose{Position=new P(-1.6f,0,-5.65f)};slew=0;slewSpeed=0;
            bv=sv=cv=0;
            stage=0;dwell=0;paused=false;remainder=0;limited=false;
            art.SetStage(0);hud.Pause(false);fastLook=true;
            rig.Place(drive,joints,0);
        }

        void Update()
        {
            if(!Ready)return;
            float dt=Mathf.Min(.06f,Time.unscaledDeltaTime);
            if(dt<=0)dt=FixedStep;
            fps=Mathf.Lerp(fps,1/Mathf.Max(.002f,Time.unscaledDeltaTime),.07f);
            if(Input.GetKeyDown(KeyCode.Escape)){paused=!paused;hud.Pause(paused);}
            if(Input.GetKeyDown(KeyCode.Backspace)||Input.GetKeyDown(KeyCode.Home))ResetMachine();
            if(Input.GetKeyDown(KeyCode.F1)){keys=!keys;hud.KeysShown(keys);}
            if(Input.GetKeyDown(KeyCode.F3)){diag=!diag;hud.DiagShown(diag);}
            if(Input.GetKeyDown(KeyCode.M))mute=!mute;
            if(Input.GetKeyDown(KeyCode.V)||Input.GetKeyDown(KeyCode.C)){cab=!cab;fastLook=true;}
            Vector3 cursor=Input.mousePosition;
            if(!paused&&Input.GetMouseButton(1)&&!Input.GetMouseButtonDown(1))
            {
                var delta=cursor-lastCursor;
                if(cab)
                {
                    cabYaw=Mathf.Clamp(cabYaw+delta.x*.138f,-92f,92f);cabPitch=Mathf.Clamp(cabPitch-delta.y*.128f,-45f,55f);
                }
                else
                {
                    orbitYaw=RigMath.Wrap(orbitYaw+delta.x*.142f,360f);orbitElevation=Mathf.Clamp(orbitElevation-delta.y*.14f,4f,76f);
                }
            }
            lastCursor=cursor;
            if(!paused&&!cab)orbitDistance=Mathf.Clamp(orbitDistance-Input.mouseScrollDelta.y*1.35f,5.9f,25f);
            creep=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            brake=Input.GetKey(KeyCode.Space);
            float work=0;
            if(!paused)
            {
                float forward=Axis(KeyCode.W,KeyCode.S);
                float steering=Axis(KeyCode.D,KeyCode.A);
                float controlSlew=Axis(KeyCode.E,KeyCode.Q);
                float boom=Axis(KeyCode.R,KeyCode.F);
                float stick=Axis(KeyCode.G,KeyCode.T);
                float tool=Axis(KeyCode.Y,KeyCode.H);
                work=Mathf.Clamp01(.30f*Mathf.Abs(controlSlew)+.62f*Mathf.Abs(boom)+.54f*Mathf.Abs(stick)+.44f*Mathf.Abs(tool));
                Advance(dt,forward,steering,controlSlew,boom,stick,tool);
            }
            audio.Step(dt,paused?0:drive.Left,paused?0:drive.Right,work,cab,mute||paused);
            hudClock+=dt;
            if(hudClock>.09f||paused)
            {
                hudClock=0;
                hud.Update(stage,dwell,cab,creep,brake,!mute,(Mathf.Abs(drive.Left)+Mathf.Abs(drive.Right))*.5f,
                  Mathf.Max(0,rig.Solve.GroundGap),Mathf.RoundToInt(slew),limited,rig.Spec.trianglesMoving,fps);
            }
        }

        public void Advance(float dt,float forward,float steer,float angular,float up,float crowd,float curl)
        {
            if(!Ready)return;
            var start=joints;
            remainder+=Mathf.Clamp(dt,0,.08f);
            limited=false;
            int steps=0;
            while(remainder>=FixedStep&&steps++<12)
            {
                remainder-=FixedStep;
                drive.Step(forward,steer,creep,brake,rig.Spec.gauge,FixedStep);
                float slow=creep?.56f:1f;
                slewSpeed=RigMath.Approach(slewSpeed,angular*49f*slow,110f*FixedStep);
                slew=RigMath.Wrap(slew+slewSpeed*FixedStep+180f,360f)-180f;
                bv=RigMath.Approach(bv,up*21f*slow,92f*FixedStep);
                sv=RigMath.Approach(sv,crowd*32f*slow,112f*FixedStep);
                cv=RigMath.Approach(cv,curl*43f*slow,145f*FixedStep);
                var old=joints;
                joints=rig.Kinematics.Step(joints,bv*FixedStep,sv*FixedStep,cv*FixedStep);
                limited|=Mathf.Abs(bv*FixedStep-(joints.Boom-old.Boom))>.012f ||
                    Mathf.Abs(sv*FixedStep-(joints.Stick-old.Stick))>.015f ||
                    Mathf.Abs(cv*FixedStep-(joints.Curl-old.Curl))>.02f;
            }
            rig.Place(drive,joints,slew,Mathf.Abs(joints.Boom-start.Boom)+Mathf.Abs(joints.Stick-start.Stick)+Mathf.Abs(joints.Curl-start.Curl)>.0001f);
            Exercise(dt);
        }

        void Exercise(float dt)
        {
            if(stage>=2)return;
            bool ok;
            if(stage==0)
            {
                Vector3 offset=YardArt.Dock-MachinePosition;
                ok=Mathf.Abs(offset.x)<.83f&&Mathf.Abs(offset.z)<1.07f&&Mathf.Abs(drive.Left)+Mathf.Abs(drive.Right)<.28f;
            }
            else
            {
                Vector3 offset=YardArt.Spot-rig.ToolTarget;
                ok=new Vector2(offset.x,offset.z).sqrMagnitude<.86f*.86f&&Mathf.Abs(offset.y)<.55f;
            }
            dwell=ok?dwell+dt:0;
            if(dwell>(stage==0?.63f:.98f)){stage++;art.SetStage(stage);dwell=0;}
        }

        void LateUpdate()
        {
            if(!Ready)return;
            rig.DrawTracks();
            Vector3 want;Quaternion look;float fov;
            if(cab)
            {
                (want,look)=rig.DriverView(cabYaw,cabPitch);fov=66f;view.nearClipPlane=.042f;
            }
            else
            {
                var p=rig.Base.TransformPoint(new Vector3(0,1.46f,1.2f));
                Vector3 focus=Vector3.Lerp(p,rig.WorkFocus(),.24f);
                want=focus+Quaternion.Euler(orbitElevation,orbitYaw,0)*Vector3.back*orbitDistance;
                want=new Vector3(Mathf.Clamp(want.x,-24.3f,24.3f),Mathf.Max(.48f,want.y),Mathf.Clamp(want.z,-24.3f,24.3f));
                look=Quaternion.LookRotation(focus-want,Vector3.up);fov=51f;view.nearClipPlane=.075f;
            }
            float blend=fastLook||cab?1f:1f-Mathf.Exp(-9.5f*Mathf.Min(.09f,Time.unscaledDeltaTime));
            view.transform.SetPositionAndRotation(Vector3.Lerp(view.transform.position,want,blend),Quaternion.Slerp(view.transform.rotation,look,blend));
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,fov,blend);fastLook=false;
        }
        static float Axis(KeyCode pos,KeyCode neg)=>(Input.GetKey(pos)?1f:0f)-(Input.GetKey(neg)?1f:0f);
    }

    internal static class ViewFocus
    {
        public static Vector3 WorkFocus(this MachineRig r)
        {
            Vector3 tip=r.ToolTarget;
            return new Vector3(tip.x,Mathf.Max(1.48f,tip.y),tip.z);
        }
    }
}
