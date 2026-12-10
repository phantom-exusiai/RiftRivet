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
        int slot, page, destination;
        string confirm = "", selected = "", editName;
        Stack<Blueprint> history = new Stack<Blueprint>();
        Camera view; GameObject display, ghost; Mount candidate, moving;
        float angle = -62, tilt;
        bool mouseOrbit, suppressInstall;
        Vector2 orbitPointer;
        bool HasMouseOrbit => page==0 || page==1;
        float LeftPanelWidth => page==5?300:page==0?218:245;
        Quaternion DisplayRotation => Quaternion.AngleAxis(HasMouseOrbit?tilt:0,view.transform.right)*Quaternion.Euler(0,angle,0);
        Vector2 scroll, detailScroll;
        InputAction point, click;
        void Start()
        {
            Store = new ProfileStore(SavePath);
            view = DeckView.Rig(3.05f, transform); view.transform.position = new Vector3(3.2f, 4.8f, 6.8f); view.transform.LookAt(Vector3.zero); BridgeStyle.DockScenery(view);
            point = InputSystem.actions.FindAction("UI/Point"); click = InputSystem.actions.FindAction("UI/Click");
            point.Enable(); click.Enable(); LoadSlot(Store.Current.defaultSlot);
        }
        public void LoadSlot(int index)
        {
            slot = index; Ship = Store.Current.Filled(index) ? Store.Current.slots[index].Copy() : new Blueprint { name = "新方案" };
            editName = Ship.name; history.Clear(); Cancel(); selected = ""; Refresh();
            Notice = string.Join(" · ", Yard.Problems(Ship, Store.Current).Select(SocketMessage));
        }
        public void Inspect(string socket)
        {
            selected = socket; Refresh();
        }
        public void Orbit(float degrees)
        {
            angle = (angle + degrees) % 360; display.transform.rotation = DisplayRotation;
        }
        void Refresh()
        {
            if (display) { display.SetActive(false); Destroy(display); }
            display = DeckView.Ship(Ship, transform); display.transform.rotation = DisplayRotation;
            var item=string.IsNullOrEmpty(selected)?null:display.transform.Find(selected);
            if(item)DeckView.Tint(item.gameObject,DeckView.Gold);
            if(candidate!=null)UpdateTooling();
        }
        public void SelectPart(string id, Mount original = null)
        {
            Teach(0);
            Cancel(); moving = original; candidate = original?.Copy() ?? new Mount(id, "");
            UpdateTooling();
        }
        static Material projection;
        public string Preview(string node)
        {
            candidate.socket = node; var s = Yard.Sockets(Ship.Hull).First(n => n.id == node);
            if (!ghost){
                ghost = DeckView.Model(display.transform, s, candidate);
                if(!projection)projection=new Material(Resources.Load<Shader>("Dock/FitProjection"));
                foreach(var r in ghost.GetComponentsInChildren<MeshRenderer>())
                    r.sharedMaterials=Enumerable.Repeat(projection,r.sharedMaterials.Length).ToArray();
            }
            ghost.transform.localPosition = Yard.Origin(s, candidate);
            ghost.transform.localRotation = Quaternion.Euler(0, candidate.yaw, 0);
            var error = FitError(candidate);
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
            string error = FitError(candidate); if (error != "") { Notice = error; Teach(1); return false; }
            history.Push(Ship.Copy()); if (moving != null) Ship.mounts.Remove(moving);
            Ship.mounts.Add(candidate); selected = candidate.socket;var name=Catalog.Find(candidate.part).name; Cancel(); Refresh(); Teach(1);Teach(2); Notice = name+"已装入"+SlotName(selected); return true;
        }
        public void CancelDialog() { confirm = ""; }
        public void Cancel() { ClearTooling();if (ghost) { ghost.SetActive(false); Destroy(ghost); } ghost = null; candidate = null; moving = null; }
        public void Remove(string node)
        {
            var part = Ship.At(node); if (part == null) return;
            history.Push(Ship.Copy()); Ship.mounts.Remove(part); Cancel(); Refresh(); Notice = SlotName(node) + " 已拆卸";
        }
        public void UndoEdit() { if (history.Count == 0) return; Cancel(); Ship = history.Pop(); Refresh(); Notice = "已撤销"; }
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
        bool InShipView(Vector2 p)=>p.x>=(16+LeftPanelWidth)*Scale && p.x<=Screen.width-265*Scale &&
            p.y>=96*Scale && p.y<=Screen.height-80*Scale;
        void Update() => ReadControls();
        public void ReadControls()
        {
            if (!view) return;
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
            Notice=error==""?SlotName(hovered.node.id)+" · 可吸附，松开左键安装":
                hovered.matching&&hovered.occupant!=null?OccupiedHint(hovered):SlotName(hovered.node.id)+" · "+error;
            if (!suppressInstall && click.WasReleasedThisFrame()) Install();
        }
        public bool Launch(bool trial)
        {
            var errors = Yard.Problems(Ship, Store.Current); if (errors.Count > 0) { Notice = string.Join("\n", errors.Select(SocketMessage)); return false; }
            return GetComponentInParent<GameplayFlow>().Depart(Ship, trial, tier);
        }
        void OnGUI()
        {
            if (!display) return; BeginUI();
            Panel(new Rect(14,12,W-28,64)); GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(160)); Heading("RIFT RIVET"); GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            int nextPage=GUILayout.SelectionGrid(page,Facilities,Facilities.Length,GUILayout.Width(Mathf.Min(W-240,650)),GUILayout.Height(39));
            if(nextPage!=page)OpenFacility(nextPage);
            GUILayout.EndHorizontal();GUILayout.EndArea();
            DrawTargets();
            if(page==6){Showroom();return;}
            if(page==2){InventoryScreen();return;}
            Panel(new Rect(14,86,LeftPanelWidth,H-192));Heading(FacilityTitles[page]);
            scroll = GUILayout.BeginScrollView(scroll);
            if (page == 0)
            {
                GUILayout.Label("部件目录");
                foreach (var p in Catalog.Data.parts)
                {
                    var rect = GUILayoutUtility.GetRect(new GUIContent(p.name), GUI.skin.button, GUILayout.MinHeight(42));

                    GUI.Box(rect, "", GUI.skin.button);
                    GUI.DrawTexture(new Rect(rect.x+4,rect.y+2,34,34),p.Icon);
                    GUI.Label(new Rect(rect.x+44,rect.y+1,rect.width-45,22),p.name);
                    var owned=Store.Current.stock.Find(x=>x.id==p.id);
                    GUI.Label(new Rect(rect.x+44,rect.y+20,rect.width-45,21),Progression.Rarities[p.rarity]+" · "+(owned.unlocked?"库存 "+owned.count:"锁定"),BridgeStyle.Caption);
                    if (Event.current.type == EventType.MouseDown && Event.current.button==0 && rect.Contains(Event.current.mousePosition))
                    { SelectPart(p.id); Event.current.Use(); }
                }
                if (Button("撤销编辑  Z")) UndoEdit();
            }
            else if (page == 1) Blueprints();
            else FacilityPanel();
            GUILayout.EndScrollView(); GUILayout.EndArea();
            Panel(new Rect(W - 260, 86, 246, H - 192)); if(page==0&&inspectOccupant!=null&&Button("查看已装部件 · "+Catalog.Find(inspectOccupant.part).name)){
                string target=inspectOccupant.socket;Cancel();Inspect(target);detailScroll=Vector2.zero;
            }
            detailScroll = GUILayout.BeginScrollView(detailScroll);
            var pick=page==0&&candidate==null?Ship.At(selected):null;
            if(pick!=null){
                var detail=Catalog.Find(pick.part);
                Heading(SlotName(selected));
                if(detail!=null){GUILayout.Label(detail.name);GUILayout.Label(detail.PreviewImage,GUILayout.Height(62));}
                GUILayout.BeginHorizontal();
                if(Button("移动"))SelectPart(pick.part,pick);
                if(Button("拆卸"))Remove(pick.socket);
                GUILayout.EndHorizontal();
                if(Button("切换涂装")){history.Push(Ship.Copy());pick.variant=1-pick.variant;Refresh();}
                if(detail!=null)GUILayout.Label(detail.effect);
            }
            Heading(Ship.name); GUILayout.Label(Yard.Stats(Ship, Store.Current).ToString());
            var errors = Yard.Problems(Ship, Store.Current); Heading(errors.Count == 0 ? "已就绪" : "出征预检"); GUILayout.Label(string.Join("\n", errors.Select(SocketMessage)));
            if (page == 0)
            {
                foreach (var m in Ship.mounts.ToArray())
                    if (Button((selected == m.socket ? "◆ " : "") + SlotName(m.socket) + "  " + (Catalog.Find(m.part)?.name ?? m.part))) { Cancel();Inspect(m.socket); }

            }
            GUILayout.EndScrollView(); GUILayout.FlexibleSpace(); if (Button("试飞")) Launch(true); if (page != 5 && Button("虫洞导航")) OpenFacility(5); GUILayout.EndArea();
            Panel(new Rect(8, H - 82, W - 16, 74));
            GUILayout.Label(string.IsNullOrEmpty(Notice)?TutorialHint:Notice);
            GUILayout.Label(page==0?(candidate!=null?"右键拖动转船   ·   Q/E 环视   ·   R 旋转部件   ·   方向键微调   ·   Esc 取消":"从左侧目录选件   ·   点击已装部件查看详情   ·   右键拖动转船   ·   Q/E 环视"):page==1?"在船体预览区按住右键拖动，可环视和俯仰":TutorialHint); GUILayout.EndArea();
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
