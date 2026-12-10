using System;
using System.Linq;
using UnityEngine;

namespace RiftRivet
{
    public partial class Hangar
    {
        static readonly string[] Facilities = { "组装", "蓝图", "仓库", "研究", "任务", "导航", "展示" };
        static readonly string[] FacilityTitles={"装配工作台","蓝图库","物资仓库","永久研究","任务终端","虫洞星图","飞船展示"};
        void Showroom()
        {
            Panel(new Rect(14,H-122,W-28,106));
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(150));Heading(Ship.name);
            GUILayout.Label(shipRole+"型飞船");GUILayout.EndVertical();
            GUILayout.BeginVertical();GUILayout.BeginHorizontal();
            foreach(var mount in Ship.mounts)
                if(GUILayout.Button(new GUIContent(Catalog.Find(mount.part)?.name,Catalog.Find(mount.part)?.Icon),GUILayout.Height(40)))Inspect(mount.socket);
            GUILayout.EndHorizontal();
            var picked=Ship.At(selected);
            GUILayout.Label(picked==null?"选择部件查看安装位置":Catalog.Find(picked.part)?.effect);GUILayout.EndVertical();
            if(Button("↶"))Orbit(-30);if(Button("↷"))Orbit(30);
            GUILayout.EndHorizontal();GUILayout.EndArea();
        }
        static readonly string[] Tutorial = { "从左侧选择部件，查看船上的安装位置", "将部件移到带加号的安装座", "在兼容安装座上松开左键", "教学 · 在蓝图页保存方案", "教学 · 导航出发，击败敌舰后选择升级", "教学 · 飞至信标，按 E 撤离" };
        string TutorialHint => Store.Current.tutorial < Tutorial.Length ? Tutorial[Store.Current.tutorial] : "";
        void Teach(int step) { if (Store.Current.tutorial == step) Store.Change(p => p.tutorial++); }
        int tier, rarity, category, research = -1, expectedLevel;
        public void OpenFacility(int index)
        {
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
            switch (page)
            {
                
                case 3:
                    GUILayout.Label($"矿料 {profile.ore} · 1–5 选分支，回车确认");
                    for (int i = 0; i < 5; i++)
                    {
                        int level = profile.tech[i];
                        if (Button($"{Progression.Branches[i]}  Lv.{level}/5")) { research = i; expectedLevel = level; }
                        if (research != i) continue;
                        GUILayout.Label(Progression.Benefits[i]);
                        if (level < 5 && Button($"确认升至 {level+1} · {Progression.Cost(level)} 矿料"))
                        {
                            ConfirmResearch();
                        }
                    }
                    break;
                case 4:
                    var now = DateTime.UtcNow;
                    for (int i = 0; i < 3; i++)
                    {
                        var m = Progression.Read(profile,i,now);
                        GUILayout.Label($"{Progression.Missions[i]}\n{m.progress}/{Progression.Goals[i]} · 奖励 {Progression.Rewards[i]} 矿料");
                        if (m.claimed) GUILayout.Label("已领取");
                        else if (m.progress >= Progression.Goals[i] && Button("领取奖励")) Progression.Claim(Store,i,now);
                    }
                    break;
                case 5:
                    bool canNavigate = GUI.enabled;
                    for (int i = 0; i < Wormhole.All.Length; i++)
                    {
                        GUI.enabled = canNavigate && i <= profile.openTier;
                        if (Button((tier == i ? "◆ " : "") + Wormhole.All[i].name)) SelectTier(i);
                    }
                    GUI.enabled = canNavigate;
                    var panorama=Resources.Load<Texture2D>("Interface/Sector"+tier);
                    if(panorama)
                    {
                        var art=GUILayoutUtility.GetRect(1,63,GUILayout.ExpandWidth(true));
                        GUI.DrawTexture(art,panorama,ScaleMode.ScaleAndCrop);
                    }
                    GUILayout.Label(Wormhole.All[tier].Preview);
                    GUILayout.Label("击败敌舰后撤离可开放下一档");
                    if (Button("确认出发  ↵")) Launch(false);
                    break;
                case 6:
                    if (Button("向左旋转")) Orbit(-30);
                    if (Button("向右旋转")) Orbit(30);
                    foreach (var m in Ship.mounts)
                        if (Button(Catalog.Find(m.part)?.name ?? m.part)) Inspect(m.socket);
                    break;
            }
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
            Panel(new Rect(14,86,177,H-104));Heading("物资仓库");
            GUILayout.Label("物资类别");category=GUILayout.SelectionGrid(category,classes,2);
            GUILayout.Space(12);GUILayout.Label("稀有度");
            rarity=GUILayout.SelectionGrid(rarity,new[]{"全部品质"}.Concat(Progression.Rarities).ToArray(),2);
            GUILayout.EndArea();
            Panel(new Rect(201,86,W-465,H-104));inventoryScroll=GUILayout.BeginScrollView(inventoryScroll);
            if(category<=1)
            {
                Heading("材料");
                if(rarity<=1)GUILayout.Label($"矿料    ×{profile.ore}    远征 / 任务");
                for(int i=0;i<5;i++)if(rarity==0||rarity==i+1)
                    GUILayout.Label($"{Wormhole.All[i].material}    ×{profile.materials[i]}    {Wormhole.All[i].theme}");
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
                    GUI.Box(rect,"");GUI.DrawTexture(rect,part.PreviewImage,ScaleMode.ScaleToFit);
                    if(GUI.Button(rect,"",GUIStyle.none))inspected=part.id;
                    if(Button(part.name))inspected=part.id;
                    GUILayout.Label($"{Progression.Rarities[part.rarity]} · 拥有 {stock.count} 件",BridgeStyle.Caption);
                    GUILayout.EndVertical();
                    if(index%columns==columns-1 || index==entries.Length-1)GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();GUILayout.EndArea();
            Panel(new Rect(W-252,86,238,H-104));
            var selectedPart=entries.FirstOrDefault(p=>p.id==inspected)??entries.FirstOrDefault();
            if(selectedPart!=null)
            {
                var part=selectedPart;var stock=profile.stock.Find(s=>s.id==part.id);
                Heading(part.name);GUILayout.Label(part.PreviewImage,GUILayout.Height(132));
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
