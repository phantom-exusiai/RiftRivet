using UnityEngine;

namespace RiftRivet
{
    public partial class Expedition
    {
        internal struct DamageTrail
        {
            float previous, hitAt;
            public float Flash => previous > 0 ? Mathf.Clamp01(1 - (Time.time-hitAt)/.16f) : 0;
            public float Remaining(float health)
            {
                float t = Mathf.InverseLerp(.18f,.62f,Time.time-hitAt);
                return Mathf.Lerp(Mathf.Max(health,previous),health,Mathf.SmoothStep(0,1,t));
            }
            public void Hit(float before)
            {
                previous = Remaining(before);
                hitAt = Time.time;
            }
        }

        DamageTrail hullDamage;
        GUIStyle hpText;

        void HealthBar(Rect rect, float health, float max, DamageTrail trail, Color tint)
        {
            BridgeStyle.Rule(rect,new Color(.38f,.49f,.49f));
            Rect track = new Rect(rect.x+1,rect.y+1,rect.width-2,rect.height-2);
            BridgeStyle.Rule(track,new Color(.07f,.11f,.14f));
            float width = track.width / Mathf.Max(1,max);
            BridgeStyle.Rule(new Rect(track.x,track.y,width*Mathf.Min(max,trail.Remaining(health)),track.height),new Color(.82f,.41f,.12f));
            BridgeStyle.Rule(new Rect(track.x,track.y,width*Mathf.Clamp(health,0,max),track.height),Color.Lerp(tint,new Color(.70f,.59f,.44f),.55f*trail.Flash));
            hpText ??= new GUIStyle(BridgeStyle.ItemName) {fontSize=12,fontStyle=FontStyle.Bold};
            string value = $"{Mathf.CeilToInt(health)} / {Mathf.CeilToInt(max)}";
            hpText.normal.textColor=Color.black;
            var shadow=rect; shadow.x--; GUI.Label(shadow,value,hpText);
            shadow.x+=2; GUI.Label(shadow,value,hpText);
            shadow=rect; shadow.y--; GUI.Label(shadow,value,hpText);
            shadow.y+=2; GUI.Label(shadow,value,hpText);
            hpText.normal.textColor=Color.white; GUI.Label(rect,value,hpText);
        }

        string FoeName(Foe foe) => foe.kind==3 ? region.boss : (foe.elite?"精英 · ":"")+Types[foe.kind];

        GUIStyle contactTitle;

        void DrawEnemyContacts()
        {
            if(Event.current.type!=EventType.Repaint)return;
            var locked=target>=0 && target<foes.Count ? foes[target] : null;
            foreach(var foe in foes)
                if(foe!=locked)DrawContact(foe,false);
            if(locked!=null)DrawContact(locked,true);
        }

        void DrawContact(Foe foe,bool locked)
        {
            if(!foe.model.activeSelf)return;
            var center=view.WorldToScreenPoint(foe.model.transform.position);
            if(center.z<=0 || center.x<0 || center.y<0 || center.x>Screen.width || center.y>Screen.height)return;
            float x=center.x/Scale, y=(Screen.height-center.y)/Scale;
            float radius=(foe.kind==3?3.6f:foe.kind==2?2.6f:2.1f)*H/(2*view.orthographicSize);
            if(locked)DrawLockCorners(x,y,radius);

            string state=foe.Weak?" · 弱点":foe.phase?" · II":"";
            string title=FoeName(foe)+state;
            contactTitle??=new GUIStyle(BridgeStyle.ItemName){fontSize=14,fontStyle=FontStyle.Bold};
            float width=Mathf.Max(88,contactTitle.CalcSize(new GUIContent(title)).x+16);
            const float height=35;
            var plate=new Rect(Mathf.Clamp(x-width/2,2,W-width-2),y-radius-height-3,width,height);
            if(plate.yMax<=0)return;
            GUI.Box(plate,GUIContent.none);
            contactTitle.normal.textColor=locked?DeckView.Gold:Color.white;
            GUI.Label(new Rect(plate.x,plate.y,plate.width,19),title,contactTitle);
            HealthBar(new Rect(plate.x+4,plate.y+19,plate.width-8,14),foe.hp,foe.max,foe.damageTrail,new Color(.59f,.22f,.19f));
            if(locked)BridgeStyle.Rule(new Rect(plate.x+4,plate.y,plate.width-8,1),DeckView.Gold);
        }

        static void DrawLockCorners(float x,float y,float radius)
        {
            for(int i=0;i<4;i++)
            {
                bool left=(i&1)==0, top=(i&2)==0;
                float edgeX=x+(left?-radius:radius),edgeY=y+(top?-radius:radius);
                BridgeStyle.Rule(new Rect(edgeX-(left?0:7),edgeY-(top?0:2),7,2),DeckView.Gold);
                BridgeStyle.Rule(new Rect(edgeX-(left?0:2),edgeY-(top?0:7),2,7),DeckView.Gold);
            }
        }
    }
}
