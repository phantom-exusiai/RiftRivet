using UnityEngine;

namespace RiftRivet
{
    public partial class Expedition
    {
        const float RewardDuration=2.8f;
        bool rewardPending;
        float rewardTime;
        string rewardTitle, rewardDetail;
        Color rewardTint;
        Rect RewardArea => new Rect((W-298)*.5f,16,298,55);

        void QueueRewardFeedback(int skill,float beforeHP,float beforeEnergy)
        {
            int supply=skill-RunEffects.Names.Length;
            if(supply<0)
            {
                int rank=Effects.Levels[skill];
                float scale=skill==1 ? 100 : 1;
                float before=SkillValue(skill,rank-1)*scale, after=SkillValue(skill,rank)*scale;
                rewardTitle=$"{RunEffects.Names[skill]}   Lv.{rank}";
                rewardDetail=$"{Metric[skill]}   {before:0.##}{Units[skill]} → {after:0.##}{Units[skill]}";
            }
            else
            {
                rewardTitle=SupplyTitles[supply];
                rewardDetail=supply switch {
                    0 => HP>beforeHP ? $"舰体修复   {beforeHP:0.#} → {HP:0.#} HP" : "舰体耐久已满",
                    1 => Energy>beforeEnergy ? $"能量补充   {beforeEnergy:0.#} → {Energy:0.#} EU" : "舰体能量已满",
                    _ => "主炮、副炮与维修脉冲已就绪"
                };
            }
            rewardTint=skill switch {
                0 or 6 or 10 => DeckView.Gold,
                1 or 7 => new Color(.58f,.68f,1f),
                5 or 8 => Gain,
                _ => DeckView.Cyan
            };
            rewardPending=true;
        }

        void UpdateRewardFeedback(float dt)
        {
            if(!rewardPending)
            {
                rewardTime=Mathf.Max(0,rewardTime-dt);
                return;
            }
            rewardPending=false;
            rewardTime=RewardDuration;
            PrepareHullSweep();
            var center=Player.transform.position+Vector3.up;
            for(int i=0;i<3;i++)
                Round(Motion.RewardArc,center,rewardTint,2.9f,.94f,Player.transform,i*Mathf.PI*2/3);
            for(int i=0;i<12;i++)
            {
                float angle=i*Mathf.PI/6;
                var ray=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Emit(ions,center+ray*2.9f,-ray*4.8f,rewardTint,.55f,.50f);
            }
        }

        void DrawRewardFeedback()
        {
            if(rewardTime<=0 || Event.current.type!=EventType.Repaint)return;
            var rect=RewardArea;
            float elapsed=RewardDuration-rewardTime;
            float enter=Mathf.SmoothStep(0,1,elapsed/.16f);
            float opacity=enter*Mathf.Clamp01(rewardTime/.42f);
            rect.y-=6*(1-enter);
            var previous=GUI.color;
            GUI.color=new Color(previous.r,previous.g,previous.b,previous.a*opacity);
            BridgeStyle.Banner(rect,BridgeStyle.SceneArt.Return,rewardTitle,rewardDetail);
            BridgeStyle.Rule(new Rect(rect.x,rect.yMax-2,rect.width*rewardTime/RewardDuration,2),rewardTint);
            GUI.color=previous;
        }
    }
}
