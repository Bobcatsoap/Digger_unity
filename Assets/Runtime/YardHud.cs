using UnityEngine;
using UnityEngine.UIElements;

namespace DiggerPC
{
    internal sealed class YardHud
    {
        readonly Label stageStatus,stepInfo,viewLabel,travelLabel,toolLabel,diagnostics,pausedStatus;
        readonly VisualElement keyCard, pause, statusDot;
        readonly VisualElement root;
        readonly Color noSignal=new Color(.9f,.65f,.27f);
        readonly Color green=new Color(.5f,.81f,.67f);
        static readonly Color Paper=new Color(.89f,.89f,.84f);
        static readonly Color Muted=new Color(.63f,.66f,.63f);
        static readonly Color Gold=new Color(.93f,.69f,.19f);
        static readonly Color Panel=new Color(.055f,.074f,.073f,.94f);
        static readonly Color Line=new Color(.36f,.39f,.34f,.68f);

        public YardHud(Transform owner)
        {
            var host=MachineRig.Node("Shift HUD",owner).gameObject;host.SetActive(false);
            var panel=ScriptableObject.CreateInstance<PanelSettings>();
            panel.name="Shift HUD 1080p";panel.scaleMode=PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution=new Vector2Int(1920,1080);panel.screenMatchMode=PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match=.63f; panel.sortingOrder=100;
            var theme=Resources.Load<ThemeStyleSheet>("Cat320/YardTheme");if(theme)panel.themeStyleSheet=theme;
            var document=host.AddComponent<UIDocument>();document.panelSettings=panel;host.SetActive(true);
            root=document.rootVisualElement;root.pickingMode=PickingMode.Ignore;
            var header=Card(32,31,350);
            var tag=Text("PLANT TRAINING   /   YARD 07",14,Gold,true);
            tag.style.letterSpacing=2.2f;header.Add(tag);
            Label title=Text("CAT 320   PRACTICE",28,Paper,true);title.style.marginTop=2;header.Add(title);
            VisualElement rule=Rule();header.Add(rule);
            var r=Row();header.Add(r);
            statusDot=new VisualElement { pickingMode=PickingMode.Ignore };
            statusDot.style.width=8;statusDot.style.height=8;statusDot.style.marginRight=9;
            statusDot.style.marginTop=8;Round(statusDot,4);r.Add(statusDot);
            stageStatus=Text("",16,Paper,true);r.Add(stageStatus);
            stepInfo=Text("",15,Muted);stepInfo.style.whiteSpace=WhiteSpace.Normal;stepInfo.style.minHeight=32;header.Add(stepInfo);
            root.Add(header);

            keyCard=Card(32,0,346);
            keyCard.style.top=StyleKeyword.Auto;keyCard.style.bottom=32;
            var keyTitle=Text("KEYBOARD + MOUSE",13,Gold,true);keyTitle.style.letterSpacing=1.9f;keyCard.Add(keyTitle);
            keyCard.Add(Rule());
            Keys(keyCard,"W A S D","Travel and steer");
            Keys(keyCard,"Q / E","Slew left / right");
            Keys(keyCard,"R / F","Boom up / down");
            Keys(keyCard,"T / G","Stick in / out");
            Keys(keyCard,"Y / H","Curl / dump");
            Keys(keyCard,"RMB / Wheel","Look / zoom");
            Keys(keyCard,"V","Cab / outside");
            Keys(keyCard,"Space / Shift","Brake / creep");
            Keys(keyCard,"Backspace","Reset machine");
            var help=Text("F1  Keys     F3  Stats     M  Mute     Esc  Pause",13,Muted);
            help.style.marginTop=11;keyCard.Add(help);root.Add(keyCard);

            var status=Card(0,0,268);status.style.left=StyleKeyword.Auto;status.style.top=StyleKeyword.Auto;
            status.style.right=32;status.style.bottom=32;
            viewLabel=Text("",14,Gold,true);viewLabel.style.letterSpacing=1.6f;status.Add(viewLabel);status.Add(Rule());
            travelLabel=Text("",18,Paper,true);status.Add(travelLabel);toolLabel=Text("",15,Muted);status.Add(toolLabel);
            diagnostics=Text("",13,new Color(.62f,.71f,.69f));diagnostics.style.marginTop=5;status.Add(diagnostics);
            root.Add(status);

            pause=new VisualElement{pickingMode=PickingMode.Ignore};
            pause.style.position=Position.Absolute;pause.style.left=0;pause.style.right=0;pause.style.top=0;pause.style.bottom=0;
            pause.style.backgroundColor=new Color(.041f,.049f,.046f,.56f);
            pause.style.alignItems=Align.Center;pause.style.justifyContent=Justify.Center;
            var prompt=Card(0,0,380);prompt.style.position=Position.Relative;
            prompt.Add(Text("CONTROLS ON HOLD",13,Gold,true));prompt.Add(Text("Yard paused",31,Paper,true));prompt.Add(Rule());
            pausedStatus=Text("Esc  Resume   ·   Backspace  Reset",17,Muted);
            prompt.Add(pausedStatus);pause.Add(prompt);root.Add(pause);
            Pause(false);
        }

        public void Pause(bool p) => pause.style.display=p?DisplayStyle.Flex:DisplayStyle.None;
        public void KeysShown(bool p) => keyCard.style.display=p?DisplayStyle.Flex:DisplayStyle.None;
        public void DiagShown(bool p) => diagnostics.style.display=p?DisplayStyle.Flex:DisplayStyle.None;
        public void Update(int stage,float linger,bool cab,bool slow,bool brake,bool sound,float speed,float height,float slew,bool limit,int tri,float fps)
        {
            statusDot.style.backgroundColor=stage==2||linger>.05f?green:noSignal;
            stageStatus.text=stage==0?"01  ·  PARK IN THE BAY":stage==1?"02  ·  POSITION TOOL": "03  ·  EXERCISE COMPLETE";
            stepInfo.text=stage==0?"Drive to the amber bay and stop in its centre.":stage==1?
              "Slew and lower the bucket to the amber ring, about 0.7 m above the ground. Hold for one second.":
              "Free practice is still active. Reset to run the exercise again.";
            viewLabel.text=cab?"CAB   /   OPERATOR":"EXTERIOR   /   ORBIT";
            travelLabel.text=string.Format("{0,4:0.0} km/h   {1}",speed*3.6f,brake?"BRAKE":slow?"CREEP":"TRAVEL");
            toolLabel.text=string.Format("Tool {0:0.00} m   ·   {1}{2}",height,limit?"JOINT LIMIT":(slew+360f)%360f+"° swing",sound?"":"   ·   MUTED");
            diagnostics.text=$"{fps:0} FPS   /   {tri/1000f:F0}k machine tris";
        }

        static VisualElement Card(float left,float top,float width)
        {
            var v=new VisualElement {pickingMode=PickingMode.Ignore};
            v.style.position=Position.Absolute;v.style.left=left;v.style.top=top;v.style.width=width;
            v.style.backgroundColor=Panel;v.style.borderTopWidth=1;v.style.borderBottomWidth=1;
            v.style.borderLeftWidth=1;v.style.borderRightWidth=1;
            v.style.borderTopColor=Line;v.style.borderBottomColor=Line;v.style.borderLeftColor=Line;v.style.borderRightColor=Line;
            v.style.paddingTop=14;v.style.paddingBottom=14;v.style.paddingLeft=16;v.style.paddingRight=16;
            Round(v,8);return v;
        }
        static VisualElement Row()
        {
            var v=new VisualElement{pickingMode=PickingMode.Ignore};v.style.flexDirection=FlexDirection.Row;return v;
        }
        static VisualElement Rule()
        {
            var v=new VisualElement{pickingMode=PickingMode.Ignore};v.style.height=1;v.style.backgroundColor=Line;
            v.style.marginTop=7;v.style.marginBottom=7;return v;
        }
        static void Round(VisualElement t,int radius)
        {
            t.style.borderTopLeftRadius=radius;t.style.borderTopRightRadius=radius;
            t.style.borderBottomLeftRadius=radius;t.style.borderBottomRightRadius=radius;
        }
        static Label Text(string s,int size,Color color,bool strong=false)
        {
            var l=new Label(s){pickingMode=PickingMode.Ignore};
            l.style.fontSize=size;l.style.color=color;l.style.marginTop=0;l.style.marginBottom=0;
            l.style.marginLeft=0;l.style.marginRight=0;
            l.style.unityFontStyleAndWeight=strong?FontStyle.Bold:FontStyle.Normal;
            return l;
        }
        static void Keys(VisualElement p,string key,string task)
        {
            var v=Row();
            v.style.alignItems=Align.Center;v.style.justifyContent=Justify.SpaceBetween;v.style.minHeight=27;
            var t=Text(key,14,Paper,true);
            t.style.backgroundColor=new Color(.17f,.20f,.18f); t.style.paddingLeft=7;t.style.paddingRight=7;
            t.style.paddingTop=2;t.style.paddingBottom=3;Round(t,3);
            v.Add(t);v.Add(Text(task,15,Muted));p.Add(v);
        }
    }
}
