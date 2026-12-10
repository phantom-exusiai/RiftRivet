using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RiftRivet
{
    public partial class Hangar : ConsoleScreen
    {
        public static string SavePath
        {
            get
            {
#if UNITY_EDITOR
            var testPath=UnityEditor.SessionState.GetString("RiftRivet.AcceptancePath","");
            if(testPath!="")return testPath;
#endif
                if (FleetReview.Active) return Path.Combine(FleetReview.Folder,"hangar.json");
                if (DesktopRunCheck.Enabled) return DesktopRunCheck.ProfilePath;
                return Path.Combine(Application.persistentDataPath, "expedition-v1.json");
            }
        }
        public ProfileStore Store { get; private set; }
        public Transform ShipDisplay => display.transform;
        public Blueprint Ship { get; private set; }
        public string Notice { get; private set; }
        int slot, page = ShowroomPage, destination;
        string confirm = "", selected = "", editName;
        Stack<Blueprint> history = new Stack<Blueprint>();
        Camera view; GameObject display, ghost; Mount candidate, moving;
        float angle = -62, tilt;
        bool mouseOrbit, suppressInstall;
        Vector2 orbitPointer;
        bool HasMouseOrbit => page==0 || page==1 || page==ShowroomPage;
        float LeftPanelWidth => page==5?300:page==0?218:245;
        Quaternion DisplayRotation => Quaternion.AngleAxis(HasMouseOrbit?tilt:0,view.transform.right)*Quaternion.Euler(0,angle,0);
        Vector2 scroll, detailScroll;
        internal static readonly string[] WorkbenchCategories =
            { "全部", "船体", "驾驶舱", "主武器", "副武器", "装甲", "主引擎", "辅助推进", "功能" };
        int workbenchCategory;
        GUIStyle categoryButton;
        string fabricationPart;
        internal IEnumerable<Part> WorkbenchParts => Catalog.Data.parts.Where(part =>
        {
            string group = WorkbenchCategories[workbenchCategory];
            return group == "全部" || part.category == group ||
                (part.category == "主/副武器" && (group == "主武器" || group == "副武器")) ||
                (part.category == "装甲/功能" && (group == "装甲" || group == "功能"));
        });
        internal void SelectWorkbenchCategory(int index)
        {
            if (workbenchCategory == index) return;
            Cancel();
            workbenchCategory = index;
            RefreshCategoryTargets();
            Notice = "";
            scroll = Vector2.zero;
        }
        void FocusHullCatalog()
        {
            if (page != 0 || Ship.Hull != null) return;
            workbenchCategory = Array.IndexOf(WorkbenchCategories, "船体");
            scroll = Vector2.zero;
        }
        InputAction point, click;
        void Start()
        {
            Store = new ProfileStore(SavePath);
            view = DeckView.Rig(3.05f, transform, starfield: false);
            view.transform.position = new Vector3(3.2f, 4.8f, 6.8f);
            view.transform.LookAt(Vector3.zero);
            dockScenery = BridgeStyle.DockScenery(view);
            PlaceStargate();
            point = InputSystem.actions.FindAction("UI/Point"); click = InputSystem.actions.FindAction("UI/Click");
            point.Enable(); click.Enable(); LoadSlot(Store.Current.defaultSlot);
        }
        public void LoadSlot(int index)
        {
            slot = index; Ship = Store.Current.Filled(index) ? Store.Current.slots[index].Copy() : new Blueprint { name = "新方案" };
            editName = Ship.name; history.Clear(); Cancel(); selected = ""; FocusHullCatalog(); Refresh();
            Notice = string.Join("\n", Yard.Problems(Ship, Store.Current).Select(SocketMessage));
        }
        public void Inspect(string socket)
        {
            selected = socket; Refresh();
        }
        public void Orbit(float degrees)
        {
            angle = (angle + degrees) % 360; display.transform.rotation = DisplayRotation;
        }
        Profile displayedProfile;
        ShipStats dockStats;
        string statSummary, shipRole, preflightSummary;
        readonly Dictionary<string, string> stockLabels = new Dictionary<string, string>();

        void UpdateDockSummary()
        {
            var profile = Store.Current;
            if (displayedProfile == profile) return;
            var stats = Yard.Stats(Ship, profile);
            dockStats = stats;
            var groups = string.Join("、",ShipStats.Groups.Where((g,i)=>stats.synergy[i]));
            statSummary = $"机动    {stats.speed:0.#} m/s    {stats.turn:0}°/s\n火力    {stats.atk:0.#}    减伤 {stats.def:P0}\n射程    主 {stats.main} / 副 {stats.aux} m\n能源    {stats.energy} EU    +{stats.regen}/s\n扫描    {stats.scan:0.#} m    货舱 {stats.cargo}" +
                (groups.Length>0 ? "\n组合    "+groups : "");
            shipRole = stats.Role;
            preflightSummary = string.Join("\n", Yard.Problems(Ship, profile).Select(SocketMessage));
            stockLabels.Clear();
            foreach (var stock in profile.stock)
                stockLabels[stock.id] = stock.unlocked
                    ? $"可用 {Yard.FreeCopies(Ship,profile,stock.id)} 件 · 拥有 {stock.count} 件" : "尚未解锁";
            displayedProfile = profile;
        }
        void Refresh()
        {
            displayedProfile = null;
            if (display) { display.SetActive(false); Destroy(display); }
            display = DeckView.Ship(Ship, transform); display.transform.rotation = DisplayRotation;
            var item=string.IsNullOrEmpty(selected)?null:display.transform.Find(selected);
            if (item && page == 0) WorkbenchOutline.Attach(item);
            else if (item) DeckView.Tint(item.gameObject, DeckView.Gold);
            RefreshCategoryTargets();
            if(candidate!=null)UpdateTooling();
        }
        public void SelectPart(string id, Mount original = null)
        {
            Teach(0);
            Cancel();
            var stockError = Yard.StockError(Ship, Store.Current, id, original);
            if (stockError != "")
            {
                Notice = stockError;
                if (Store.Current.stock.Exists(s => s.id == id && s.unlocked)) fabricationPart = id;
                inspectOccupant = Ship.mounts.FirstOrDefault(m => m.part == id);
                return;
            }
            moving = original; candidate = original?.Copy() ?? new Mount(id, "");
            UpdateTooling();
        }
        static Material projection;
        public string Preview(string node)
        {
            if (candidate == null) return Notice;
            candidate.socket = node; var s = Yard.Sockets(Ship.Hull).First(n => n.id == node);
            if (!ghost){
                ghost = DeckView.Model(display.transform, s, candidate);
                if(!projection)projection=new Material(Resources.Load<Shader>("Dock/FitProjection"));
                foreach(var r in ghost.GetComponentsInChildren<MeshRenderer>())
                    r.sharedMaterials=Enumerable.Repeat(projection,r.sharedMaterials.Length).ToArray();
            }
            ghost.transform.localPosition = Yard.Origin(s, candidate);
            ghost.transform.localRotation = Quaternion.Euler(0, candidate.yaw, 0);
            var error = FitError(candidate,moving,out _);
            DeckView.Tint(ghost, error == "" ? new Color(.54f,.92f,.68f) : new Color(1,.35f,.19f)); return error;
        }
        public void Adjust(int degrees, Vector3 shift)
        {
            if (candidate == null) return;
            if(degrees==0 && shift==Vector3.zero)return;
            candidate.yaw = (candidate.yaw + degrees) % 360;
            candidate.offset = Vector3.ClampMagnitude(candidate.offset + shift, .15f);
            UpdateTooling();
        }
        public bool Install()
        {
            if (candidate == null) return false;
            string error = FitError(candidate,moving,out var replaced); if (error != "") { Notice = error; Teach(1); return false; }
            history.Push(Ship.Copy()); if (moving != null) Ship.mounts.Remove(moving);
            if (replaced != null) Ship.mounts.Remove(replaced);
            Ship.mounts.Add(candidate); selected = candidate.socket;var name=Catalog.Find(candidate.part).name; Cancel(); Refresh(); Teach(1);Teach(2); Notice = replaced == null ? name+"已装入"+SlotName(selected) : SlotName(selected)+"已将"+PartName(replaced)+"换成"+name; return true;
        }
        public void CancelDialog() { confirm = ""; }
        public void Cancel() { fabricationPart = null; ClearTooling();if (ghost) { ghost.SetActive(false); Destroy(ghost); } ghost = null; candidate = null; moving = null; }
        public void Remove(string node)
        {
            var part = Ship.At(node); if (part == null) return;
            history.Push(Ship.Copy()); Ship.mounts.Remove(part); Cancel(); FocusHullCatalog(); Refresh(); Notice = SlotName(node) + " 已拆卸";
        }
        public void UndoEdit() { if (history.Count == 0) return; Cancel(); Ship = history.Pop(); FocusHullCatalog(); Refresh(); Notice = "已撤销"; }
        void EndMouseOrbit()
        {
            mouseOrbit=false;
        }
        void OnDisable()=>EndMouseOrbit();
        void OnApplicationFocus(bool focused){if(!focused)EndMouseOrbit();}
        bool ReadMouseOrbit()
        {
            var mouse=Mouse.current;
            if(mouse==null){EndMouseOrbit();return false;}
            var position=mouse.position.ReadValue();
            if(!mouseOrbit && mouse.rightButton.wasPressedThisFrame && InShipView(position)){
                mouseOrbit=true;orbitPointer=position;suppressInstall=true;
                if(candidate!=null)HidePreview();
            }
            if(!mouseOrbit){
                if(mouse.leftButton.wasPressedThisFrame)suppressInstall=false;
                return false;
            }
            var travel=(position-orbitPointer)/Scale;
            orbitPointer=position;
            tilt=Mathf.Clamp(tilt+travel.y*.32f,-80f,80f);
            Orbit(-travel.x*.38f);
            if(!mouse.rightButton.isPressed)EndMouseOrbit();
            return true;
        }
        bool InShipView(Vector2 p)
        {
            if(page==ShowroomPage)
                return p.y>=ShowroomFooterTop*Scale && p.y<=Screen.height-80*Scale;
            return p.x>=(16+LeftPanelWidth)*Scale && p.x<=Screen.width-265*Scale &&
            p.y>=96*Scale && p.y<=Screen.height-80*Scale;
        }
        void Update() => ReadControls();
        public void ReadControls()
        {
            if (!view || Launching || DockedReceipt) return;
            if(HasMouseOrbit && confirm=="" && ReadMouseOrbit())return;
            var k = Keyboard.current;
            if (page==3 && k!=null)
            {
                for(int i=0;i<5;i++)
                    if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){research=i;expectedLevel=Store.Current.tech[i];}
                if(k.enterKey.wasPressedThisFrame && research>=0){ConfirmResearch();return;}
            }
            if(page==5 && k!=null && k.enterKey.wasPressedThisFrame){Launch(false);return;}
            if (k!=null && k.escapeKey.wasPressedThisFrame) { Cancel(); confirm = ""; Notice = "已取消"; return; }
            if (page != 0 && page != 6 || confirm != "") return;
            if (k!=null && (k.qKey.isPressed || k.eKey.isPressed)) Orbit(Time.deltaTime * (k.eKey.isPressed ? 70 : -70));
            display.transform.rotation = DisplayRotation;
            if (page == 6) return;
            if (k!=null && (k.deleteKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame)) Remove(selected);
            if (k!=null && k.zKey.wasPressedThisFrame) UndoEdit();
            var mouse = point.ReadValue<Vector2>();
            if (!InShipView(mouse)) {if(candidate!=null)HidePreview();return;}
            if (candidate == null)
            {
                if (click.WasPressedThisFrame() && Physics.Raycast(view.ScreenPointToRay(mouse), out var hit))
                {
                    var m = Ship.At(hit.collider.name);
                    if (m != null) { Inspect(m.socket); Notice = Catalog.Find(m.part).name + " · " + SlotName(selected); }
                }
                return;
            }
            if (k!=null && k.rKey.wasPressedThisFrame) Adjust(15, Vector3.zero);
            var delta = k==null?Vector3.zero:new Vector3((k.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (k.leftArrowKey.wasPressedThisFrame ? 1 : 0), 0,
                (k.upArrowKey.wasPressedThisFrame ? 1 : 0) - (k.downArrowKey.wasPressedThisFrame ? 1 : 0));
            Adjust(0, delta * .05f);
            hovered=PickTarget(mouse);
            if(hovered==null){HidePreview();return;}
            if(ghost)ghost.SetActive(true);
            if(hovered.matching&&hovered.occupant!=null)inspectOccupant=hovered.occupant;
            string error=Preview(hovered.node.id);
            Notice=SlotName(hovered.node.id)+" · "+(error==""?DropHint(hovered):error);
            if (!suppressInstall && click.WasReleasedThisFrame()) Install();
        }
        public bool Launch(bool trial)
        {
            if (Launching) return false;
            var errors = Yard.Problems(Ship, Store.Current); if (errors.Count > 0) { Notice = string.Join("\n", errors.Select(SocketMessage)); return false; }
            return GetComponentInParent<GameplayFlow>().Depart(Ship, trial, tier);
        }
        internal Expedition DockedReceipt { get; set; }

        void OnGUI()
        {
            if (DockedReceipt) { DockedReceipt.DrawReceipt(); return; }
            if (!display || (Launching && launchUiAlpha <= 0)) return;
            var color = GUI.color;
            var enabledBefore = GUI.enabled;
            if (Launching)
            {
                GUI.color = new Color(color.r, color.g, color.b, color.a * launchUiAlpha);
                GUI.enabled = false;
            }
            try { DrawHangar(); }
            finally { GUI.color = color; GUI.enabled = enabledBefore; }
        }
        void DrawHangar()
        {
            BeginUI();
            UpdateDockSummary();
            Panel(new Rect(14,12,W-28,64)); GUILayout.BeginHorizontal();
            var header = GUILayoutUtility.GetRect(310,48,GUILayout.Width(310));
            bool terminal = page>=3 && page<=5;
            var art = page==2 ? BridgeStyle.SceneArt.Cargo : BridgeStyle.SceneArt.Dock;
            BridgeStyle.Banner(header,art,terminal ? "轨道船坞" : FacilityTitles[page],$"储备矿料   /   {Store.Current.ore}");
            GUILayout.FlexibleSpace();
            var tabs=GUILayoutUtility.GetRect(Mathf.Min(W-380,760),48);
            float tabWidth=tabs.width/Facilities.Length;
            for(int i=0;i<Facilities.Length;i++)
            {
                int facility=TabOrder[i];
                var tab=new Rect(tabs.x+i*tabWidth,tabs.y,tabWidth,tabs.height);
                if(BridgeStyle.FacilityTab(tab,facility,Facilities[facility],page==facility) && page!=facility) OpenFacility(facility);
            }
            GUILayout.EndHorizontal();GUILayout.EndArea();
            if (!Launching) DrawTargets();
            if(page==ShowroomPage){Showroom();return;}
            if(page==2){InventoryScreen();return;}
            if(page>=3 && page<=5){FacilityPanel();return;}
            ConsolePanel(new Rect(14,86,LeftPanelWidth,H-178));Heading(page==0 ? "部件目录" : "方案管理");
            if (page == 0)
            {
                categoryButton ??= new GUIStyle(BridgeStyle.ListButton) {
                    alignment=TextAnchor.MiddleCenter,fontSize = 13, padding = new RectOffset(1,1,1,1), margin = new RectOffset()
                };
                const int columns=3;
                const float rowHeight=24;
                int rows=(WorkbenchCategories.Length+columns-1)/columns;
                var grid=GUILayoutUtility.GetRect(1,rows*rowHeight,GUILayout.ExpandWidth(true));
                SelectWorkbenchCategory(GUI.SelectionGrid(grid,workbenchCategory,WorkbenchCategories,columns,categoryButton));
                float cellWidth=grid.width/columns;
                float left=grid.x+(workbenchCategory%columns)*cellWidth;
                float bottom=grid.y+(workbenchCategory/columns+1)*rowHeight;
                BridgeStyle.Rule(new Rect(left+5,bottom-3,cellWidth-10,3),DeckView.Gold);
            }
            scroll = GUILayout.BeginScrollView(scroll);
            if (page == 0)
            {
                foreach (var p in WorkbenchParts)
                {
                    var rect = GUILayoutUtility.GetRect(1, 42, GUILayout.ExpandWidth(true));
                    if (Event.current.type == EventType.Layout || rect.yMax < scroll.y || rect.y > scroll.y + H - 192) continue;

                    BridgeStyle.ItemBacking(new Rect(rect.x,rect.y+1,rect.width,rect.height-3),p.rarity);
                    if(candidate?.part==p.id || rect.Contains(Event.current.mousePosition))
                        BridgeStyle.Rule(new Rect(rect.x,rect.y+4,3,rect.height-8),DeckView.Gold);
                    BridgeStyle.Rule(new Rect(rect.x+4,rect.yMax-1,rect.width-8,1),new Color(.26f,.43f,.46f,.65f));
                    GUI.DrawTexture(new Rect(rect.x+4,rect.y+2,34,34),p.Icon);
                    GUI.Label(new Rect(rect.x+44,rect.y+1,rect.width-45,22),p.name);
                    stockLabels.TryGetValue(p.id, out string stockLabel);
                    GUI.Label(new Rect(rect.x+44,rect.y+20,rect.width-45,21),stockLabel ?? "尚未解锁",BridgeStyle.Caption);
                    if (Event.current.type == EventType.MouseDown && Event.current.button==0 && rect.Contains(Event.current.mousePosition))
                    { SelectPart(p.id); Event.current.Use(); }
                }
            }
            else if (page == 1) Blueprints();

            GUILayout.EndScrollView();
            if (page == 0 && Button("撤销编辑  Z")) UndoEdit();
            GUILayout.EndArea();
            ConsolePanel(new Rect(W - 260, 86, 246, H - 178)); if(page==0&&inspectOccupant!=null&&Button("查看已装部件 · "+Catalog.Find(inspectOccupant.part).name)){
                string target=inspectOccupant.socket;Cancel();Inspect(target);detailScroll=Vector2.zero;
            }
            if (page == 0 && fabricationPart != null && Button("去仓库制作"))
            {
                inspected = fabricationPart;
                category = rarity = 0;
                inventoryScroll = Vector2.zero;
                OpenFacility(2);
                Notice = "";
                GUIUtility.ExitGUI();
            }
            detailScroll = GUILayout.BeginScrollView(detailScroll);
            var pick=page==0&&candidate==null?Ship.At(selected):null;
            if(pick!=null){
                var detail=Catalog.Find(pick.part);
                Heading(SlotName(selected));
                if(detail!=null){GUILayout.Label(detail.name);BridgeStyle.PartPortrait(detail,62);}
                GUILayout.BeginHorizontal();
                if(Button("移动"))SelectPart(pick.part,pick);
                if(Button("拆卸"))Remove(pick.socket);
                GUILayout.EndHorizontal();
                if(Button("切换涂装")){history.Push(Ship.Copy());pick.variant=1-pick.variant;Refresh();}
                if(detail!=null)GUILayout.Label(detail.effect);
            }
            Heading(Ship.name); GUILayout.Label($"{shipRole}型   /   耐久 {dockStats.hp}",BridgeStyle.Caption);
            Gauge("载重",dockStats.mass,dockStats.capacity,DeckView.Gold);
            Gauge("供能",dockStats.draw,dockStats.power,DeckView.Cyan);
            GUILayout.Label(statSummary);
            GUILayout.Space(6); Heading(preflightSummary.Length == 0 ? "出征就绪" : "出征预检"); if(preflightSummary.Length>0) GUILayout.Label(preflightSummary);
            if (page == 0)
            {
                foreach (var m in Ship.mounts.ToArray())
                {
                    var part=Catalog.Find(m.part);
                    var row=GUILayoutUtility.GetRect(1,24,GUILayout.ExpandWidth(true));
                    BridgeStyle.ItemBacking(row,part?.rarity??0);
                    if (GUI.Button(row,(selected==m.socket?"◆ ":"")+SlotName(m.socket)+"  "+(part?.name??m.part),BridgeStyle.ListButton)) { Cancel();Inspect(m.socket); }
                }

            }
            GUILayout.EndScrollView(); GUILayout.FlexibleSpace(); if (Button("试飞")) Launch(true); GUILayout.EndArea();
            Panel(new Rect(14, H - 84, Mathf.Min(W - 28,760), 74));
            if(!string.IsNullOrEmpty(Notice)) GUILayout.Label(Notice.Split('\n')[0]);
            else if(page==0 && TutorialHint.Length>0) GUILayout.Label(TutorialHint);
            GUILayout.Label(page==0?(candidate!=null?"右键拖动转船   ·   Q/E 环视   ·   R 旋转部件   ·   方向键微调   ·   Esc 取消":workbenchCategory==0?"从左侧目录选件   ·   点击已装部件查看详情   ·   右键拖动转船":categoryTargets.Length==0?"请先在「船体」页签安装船架   ·   右键拖动转船":"金色 ＋ 有可用部件   ·   灰色 － 缺件或槽位受限   ·   右键拖动转船"):page==1?"在船体预览区按住右键拖动，可环视和俯仰":TutorialHint); GUILayout.EndArea();
        }
        void Blueprints()
        {
            var profile = Store.Current;
            for (int i = 0; i < 5; i++)
            {
                string name = profile.Filled(i) ? profile.slots[i].name : "空槽";
                if (Button((slot == i ? "◆ " : "") + (i + 1) + " " + name + (profile.defaultSlot == i ? " ★" : ""))) { LoadSlot(i); confirm = ""; }
            }
            editName = GUILayout.TextField(editName ?? "", 32);
            if (Button("保存 / 命名")) RequestSave(slot);
            GUILayout.Label("另存 / 复制到");
            destination = GUILayout.SelectionGrid(destination, new[] { "1", "2", "3", "4", "5" }, 5);
            if (Button("复制当前方案")) RequestSave(destination);
            if (profile.Filled(slot) && Button("设为默认")) SetDefault();
            if (profile.Filled(slot) && Button("删除方案")) RequestDelete(slot);
            if (confirm != "")
            {
                GUILayout.Label(confirm + "槽 " + (target + 1) + "？");
                if (Button("确认")) ApplySlot();
                if (Button("取消")) CancelDialog();
            }
            GUILayout.Label($"仓库矿料 {profile.ore} · 击败 {profile.kills} · 撤离 {profile.returns}");
            if (profile.records.Count > 0) GUILayout.Label(profile.records.Last().Details);
        }
        public void RequestDelete(int index) { target = index; confirm = "删除"; }
        int target;
        public void SetDefault() => Store.Change(p => p.defaultSlot = slot);
        public void RequestSave(int index)
        {
            target = index; confirm = "覆盖";
            if (!Store.Current.Filled(index)) ApplySlot();
        }
        public void ApplySlot()
        {
            if (confirm == "") return;
            if (confirm == "删除") Store.Change(p => { p.slots[target] = null; if (p.defaultSlot == target) p.defaultSlot = Mathf.Max(0, Array.FindIndex(p.slots, x => x != null && !string.IsNullOrEmpty(x.id))); });
            else
            {
                var copy = Ship.Copy(); var now = DateTime.UtcNow.ToString("o");
                if (target != slot || string.IsNullOrEmpty(copy.id)) { copy.id = Guid.NewGuid().ToString("N"); copy.created = now; }
                copy.updated = now; copy.name = string.IsNullOrWhiteSpace(editName) ? "新方案" : editName.Trim();
                Store.Change(p => p.slots[target] = copy); Teach(3);
            }
            confirm = ""; LoadSlot(target);
        }
    }
}
