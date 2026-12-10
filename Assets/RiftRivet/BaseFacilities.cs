using System;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    public partial class Hangar
    {
        static readonly string[] Facilities = { "组装", "蓝图", "仓库", "研究", "任务", "导航", "展示" };
        static readonly string[] FacilityTitles={"装配工作台","蓝图库","物资仓库","永久研究","任务终端","虫洞星图","飞船展示"};
        const int ShowroomPage=6;
        const float ShowroomFooterTop=155;
        static readonly int[] TabOrder={ShowroomPage,0,1,2,3,4,5};
        Vector2 showroomScroll;
        void Showroom()
        {
            var shell=new Rect(14,H-ShowroomFooterTop,W-28,ShowroomFooterTop-12);
            BridgeStyle.DrawConsole(shell);
            GUI.BeginGroup(new Rect(shell.x+17,shell.y+22,shell.width-34,shell.height-44));
            float width=shell.width-34;
            var picked=Ship.At(selected);
            GUILayout.BeginArea(new Rect(0,0,178,98));
            Heading(Ship.name);
            GUILayout.Label(shipRole+"型飞船   /   右键拖动环视",BridgeStyle.Caption);
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("↶ 左转",BridgeStyle.ListButton)) Orbit(-30);
            if(GUILayout.Button("↷ 右转",BridgeStyle.ListButton)) Orbit(30);
            GUILayout.EndHorizontal();GUILayout.EndArea();

            var list=new Rect(190,0,width-438,76);
            float contentWidth=Mathf.Max(list.width,Ship.mounts.Count*100);
            showroomScroll=GUI.BeginScrollView(list,showroomScroll,new Rect(0,0,contentWidth,58));
            for(int i=0;i<Ship.mounts.Count;i++)
            {
                var mount=Ship.mounts[i];
                var part=Catalog.Find(mount.part);
                var cell=new Rect(i*100,0,98,58);
                BridgeStyle.ItemBacking(cell,part.rarity);
                if(GUI.Button(cell,GUIContent.none,GUIStyle.none)) Inspect(mount.socket);
                GUI.DrawTexture(new Rect(cell.x+32,0,35,35),part.Icon,ScaleMode.ScaleToFit);
                GUI.Label(new Rect(cell.x,36,98,19),part.name,BridgeStyle.ItemName);
                if(selected==mount.socket || cell.Contains(Event.current.mousePosition))
                    BridgeStyle.Rule(new Rect(cell.x+8,56,82,2),DeckView.Gold);
            }
            GUI.EndScrollView();
            GUI.Label(new Rect(list.x,76,list.width,22),picked==null ? "选择部件查看安装位置" : Catalog.Find(picked.part)?.effect,BridgeStyle.Caption);

            var chart=new Rect(width-236,0,236,56);
            BridgeStyle.Banner(chart,BridgeStyle.SceneArt.Gate,"虫洞导航",Wormhole.All[tier].name);
            if(GUI.Button(chart,GUIContent.none,GUIStyle.none)) OpenFacility(5);
            bool canDepart=string.IsNullOrEmpty(preflightSummary);
            var depart=new Rect(chart.x,60,chart.width,36);
            if(GUI.Button(depart,canDepart ? "开始游戏   →" : "查看出征预检",GUI.skin.button))
            {
                if(canDepart) Launch(false);
                else OpenFacility(0);
            }
            BridgeStyle.Rule(new Rect(depart.x,depart.y,3,depart.height),DeckView.Gold);
            GUI.EndGroup();
        }
        static readonly string[] Tutorial = { "从左侧选择部件，查看船上的安装位置", "将部件移到带加号的安装座", "在兼容安装座上松开左键", "教学 · 在蓝图页保存方案", "教学 · 导航出发，击败敌舰后选择升级", "教学 · 飞至信标，按 E 撤离" };
        string TutorialHint => Store.Current.tutorial < Tutorial.Length ? Tutorial[Store.Current.tutorial] : "";
        void Teach(int step) { if (Store.Current.tutorial == step) Store.Change(p => p.tutorial++); }
        int tier, rarity, category, research = -1, expectedLevel;
        public void OpenFacility(int index)
        {
            if(page!=index) selected="";
            if(candidate!=null)Notice="";
            EndMouseOrbit();page = index; Cancel(); confirm = ""; research = -1; scroll = Vector2.zero; FocusHullCatalog(); Refresh();
        }
        public bool SelectTier(int value)
        {
            if (value < 0 || value >= Wormhole.All.Length || value > Store.Current.openTier) return false;
            tier = value; return true;
        }
        void ConfirmResearch()
        {
            Notice=Progression.Research(Store,research,expectedLevel)?"研究完成，属性已更新":"矿料不足或等级已变更";
            research=-1;
        }
        void FacilityPanel()
        {
            var profile = Store.Current;
            const float width=764;
            float x=(W-width)/2, y=(H-414)/2+22;
            ConsolePanel(new Rect(x,y,width,414));
            var banner=GUILayoutUtility.GetRect(1,86,GUILayout.ExpandWidth(true));
            var art=page==5 ? BridgeStyle.SceneArt.Gate : page==3 ? BridgeStyle.SceneArt.Dock : BridgeStyle.SceneArt.Cargo;
            BridgeStyle.Banner(banner,art,FacilityTitles[page],page==5 ? Ship.name : $"可用矿料   /   {profile.ore}");
            GUILayout.Space(8);
            if(page==4)
            {
                var now=DateTime.UtcNow;
                GUILayout.BeginHorizontal();
                for(int i=0;i<3;i++)
                {
                    var mission=Progression.Read(profile,i,now);
                    GUILayout.BeginVertical(GUI.skin.box,GUILayout.Width(230),GUILayout.Height(166));
                    Heading(Progression.Missions[i]);
                    Gauge("进度",mission.progress,Progression.Goals[i],DeckView.Cyan);
                    BridgeStyle.ItemRow($"奖励    {Progression.Rewards[i]} 矿料",0);
                    GUILayout.FlexibleSpace();
                    if(mission.claimed) GUILayout.Label("已领取",BridgeStyle.Caption);
                    else if(mission.progress<Progression.Goals[i]) GUILayout.Label("进行中",BridgeStyle.Caption);
                    else if(Button("领取奖励")) Progression.Claim(Store,i,now);
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                bool navigation=page==5;
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUILayout.Width(200));
                Heading(navigation ? "目标星区" : "研究分支");
                bool enabledBefore=GUI.enabled;
                int count=navigation ? Wormhole.All.Length : Progression.Branches.Length;
                for(int i=0;i<count;i++)
                {
                    GUI.enabled=enabledBefore && (!navigation || i<=profile.openTier);
                    string name=navigation ? Wormhole.All[i].name : $"{Progression.Branches[i]}   {profile.tech[i]}/5";
                    bool selected=navigation ? tier==i : research==i;
                    if(GUILayout.Toggle(selected,name,GUI.skin.button,GUILayout.Height(30)) && !selected)
                    {
                        if(navigation) SelectTier(i);
                        else {research=i;expectedLevel=profile.tech[i];}
                    }
                }
                GUI.enabled=enabledBefore; GUILayout.EndVertical(); GUILayout.Space(14);
                GUILayout.BeginVertical();
                if(navigation)
                {
                    var destination=Wormhole.All[tier];
                    var panorama=Resources.Load<Texture2D>("Interface/Sector"+tier);
                    if(panorama) GUI.DrawTexture(GUILayoutUtility.GetRect(1,65,GUILayout.ExpandWidth(true)),panorama,ScaleMode.ScaleAndCrop);
                    GUILayout.Label(destination.Preview);
                    GUILayout.Label("击败敌舰后撤离可开放下一档",BridgeStyle.Caption);
                    GUILayout.BeginHorizontal();
                    if(Button("试飞")) Launch(true);
                    if(Button("确认出发  ↵")) Launch(false);
                    GUILayout.EndHorizontal();
                }
                else if(research>=0)
                {
                    int level=profile.tech[research];
                    Heading(Progression.Branches[research]);
                    Gauge("等级",level,5,DeckView.Gold);
                    GUILayout.Label(Progression.Benefits[research]);
                    GUILayout.Space(10);
                    if(level==5) GUILayout.Label("已完成全部研究");
                    else if(Button($"确认升至 {level+1}  ·  {Progression.Cost(level)} 矿料")) ConfirmResearch();
                }
                else {Heading("选择研究分支");GUILayout.Label("按 1–5 或点击分支查看升级效果与矿料消耗。");}
                GUILayout.EndVertical();GUILayout.EndHorizontal();
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label(Notice ?? "",BridgeStyle.Caption);
            GUILayout.EndArea();
        }
        Vector2 inventoryScroll;
        string inspected="01";
        public static Part[] Filter(string category,int rarity)
        {
            return Catalog.Data.parts.Where(p=>(category=="全部类别" || category==p.category) &&
                (rarity==0 || rarity==p.rarity+1)).ToArray();
        }
        void InventoryScreen()
        {
            var profile=Store.Current;
            var classes=new[]{"全部类别","材料"}.Concat(Catalog.Data.parts.Select(p=>p.category).Distinct()).ToArray();
            ConsolePanel(new Rect(14,86,177,H-104));Heading("筛选物资");
            GUILayout.Label("物资类别");category=GUILayout.SelectionGrid(category,classes,2);
            GUILayout.Space(12);GUILayout.Label("稀有度");
            rarity=GUILayout.SelectionGrid(rarity,new[]{"全部品质"}.Concat(Progression.Rarities).ToArray(),2);
            GUILayout.EndArea();
            Panel(new Rect(201,86,W-465,H-104));inventoryScroll=GUILayout.BeginScrollView(inventoryScroll);
            if(category<=1)
            {
                Heading("材料");
                if(rarity<=1)BridgeStyle.ItemRow($"矿料    ×{profile.ore}    远征 / 任务",0);
                for(int i=0;i<5;i++)if(rarity==0||rarity==i+1)
                    BridgeStyle.ItemRow($"{Wormhole.All[i].material}    ×{profile.materials[i]}    {Wormhole.All[i].theme}",i);
            }
            var entries=Filter(classes[category],rarity);
            if(entries.Length>0)
            {
                Heading("永久部件");
                int columns=Mathf.Max(2,Mathf.FloorToInt((W-506)/135));
                for(int index=0;index<entries.Length;index++)
                {
                    if(index%columns==0)GUILayout.BeginHorizontal();
                    var part=entries[index];var stock=profile.stock.Find(s=>s.id==part.id);
                    GUILayout.BeginVertical(GUILayout.Width((W-515)/columns));
                    var rect=GUILayoutUtility.GetRect(1,77,GUILayout.ExpandWidth(true));
                    BridgeStyle.ItemBacking(rect,part.rarity);GUI.DrawTexture(rect,part.PreviewImage,ScaleMode.ScaleToFit);
                    if(inspected==part.id)BridgeStyle.Rule(new Rect(rect.x+4,rect.yMax-3,rect.width-8,2),DeckView.Gold);
                    if(GUI.Button(rect,"",GUIStyle.none))inspected=part.id;
                    if(Button(part.name))inspected=part.id;
                    GUILayout.Label($"{Progression.Rarities[part.rarity]} · 拥有 {stock.count} 件",BridgeStyle.Caption);
                    GUILayout.EndVertical();
                    if(index%columns==columns-1 || index==entries.Length-1)GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();GUILayout.EndArea();
            ConsolePanel(new Rect(W-252,86,238,H-104));
            var selectedPart=entries.FirstOrDefault(p=>p.id==inspected)??entries.FirstOrDefault();
            if(selectedPart!=null)
            {
                var part=selectedPart;var stock=profile.stock.Find(s=>s.id==part.id);
                Heading(part.name);BridgeStyle.PartPortrait(part,132);
                int fitted=Ship.mounts.Count(m=>m.part==part.id);
                GUILayout.Label($"{Progression.Rarities[part.rarity]}  /  {part.category}");
                GUILayout.Label(stock.unlocked ? stock.count>0?"已拥有":"仅解锁":"未解锁");
                GUILayout.Label($"拥有 {stock.count} 件 · 本船已装 {fitted} 件\n还能安装 {Yard.FreeCopies(Ship,profile,part.id)} 件");GUILayout.Label($"{part.mass} MU    {part.draw} EU/s");
                GUILayout.Label(part.effect);GUILayout.Label(part.starter?"来源 · 初始配给 / 制作":"来源 · 虫洞掉落 / 导航开放后制作");
                if(stock.unlocked && Button($"制作 · {2+2*part.rarity} 矿料"))Notice=Progression.Fabricate(Store,part)?"已入库":"矿料不足";
            }
            else GUILayout.Label("当前筛选没有部件");
            GUILayout.FlexibleSpace();GUILayout.Label(Notice);GUILayout.EndArea();
        }
    }
}
