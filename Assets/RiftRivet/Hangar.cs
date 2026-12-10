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
        float angle = -62;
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
            Notice = string.Join(" · ", Yard.Problems(Ship, Store.Current));
        }
        public void Inspect(string socket)
        {
            selected = socket; Refresh();
        }
        public void Orbit(float degrees)
        {
            angle = (angle + degrees) % 360; display.transform.rotation = Quaternion.Euler(0, angle, 0);
        }
        void Refresh()
        {
            if (display) { display.SetActive(false); Destroy(display); }
            display = DeckView.Ship(Ship, transform); display.transform.rotation = Quaternion.Euler(0, angle, 0);
            foreach (var s in Yard.Sockets(Ship.Hull))
            {
                var item = display.transform.Find(s.id);
                if (item && selected == s.id) DeckView.Tint(item.gameObject, DeckView.Gold);
                if (page != 0) continue;
                DeckView.Marker(display.transform, "SocketMarker_" + s.id, PrimitiveType.Cylinder, s.position + Vector3.up * .025f,
                    new Vector3(.26f, .018f, .26f), DeckView.Cyan);
            }
        }
        public void SelectPart(string id, Mount original = null)
        {
            Teach(0);
            Cancel(); moving = original; candidate = original?.Copy() ?? new Mount(id, "");
            Notice = "指向节点查看匹配结果，单击安装；Esc 取消";
        }
        public string Preview(string node)
        {
            candidate.socket = node; var s = Yard.Sockets(Ship.Hull).First(n => n.id == node);
            if (!ghost) ghost = DeckView.Model(display.transform, s, candidate);
            ghost.transform.localPosition = Yard.Origin(s, candidate);
            ghost.transform.localRotation = Quaternion.Euler(0, candidate.yaw, 0);
            var error = Yard.Check(Ship, candidate, moving);
            DeckView.Tint(ghost, error == "" ? Color.green : Color.red); return error;
        }
        public void Adjust(int degrees, Vector3 shift)
        {
            if (candidate == null) return;
            candidate.yaw = (candidate.yaw + degrees) % 360;
            candidate.offset = Vector3.ClampMagnitude(candidate.offset + shift, .15f);
        }
        public bool Install()
        {
            if (candidate == null) return false;
            string error = Yard.Check(Ship, candidate, moving); if (error != "") { Notice = error; Teach(1); return false; }
            history.Push(Ship.Copy()); if (moving != null) Ship.mounts.Remove(moving);
            Ship.mounts.Add(candidate); selected = candidate.socket; Cancel(); Refresh(); Teach(2); Notice = "安装完成 · " + selected; return true;
        }
        public void CancelDialog() { confirm = ""; }
        public void Cancel() { if (ghost) { ghost.SetActive(false); Destroy(ghost); } ghost = null; candidate = null; moving = null; }
        public void Remove(string node)
        {
            var part = Ship.At(node); if (part == null) return;
            history.Push(Ship.Copy()); Ship.mounts.Remove(part); Cancel(); Refresh(); Notice = node + " 已拆卸";
        }
        public void UndoEdit() { if (history.Count == 0) return; Cancel(); Ship = history.Pop(); Refresh(); Notice = "已撤销"; }
        void Update() => ReadControls();
        public void ReadControls()
        {
            if (!view) return;
            var k = Keyboard.current; if (k == null) return;
            if (page==3)
            {
                for(int i=0;i<5;i++)
                    if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame){research=i;expectedLevel=Store.Current.tech[i];}
                if(k.enterKey.wasPressedThisFrame && research>=0){ConfirmResearch();return;}
            }
            if(page==5 && k.enterKey.wasPressedThisFrame){Launch(false);return;}
            if (k.escapeKey.wasPressedThisFrame) { Cancel(); confirm = ""; Notice = "已取消"; return; }
            if (page != 0 && page != 6 || confirm != "") return;
            if (k.qKey.isPressed || k.eKey.isPressed) Orbit(Time.deltaTime * (k.eKey.isPressed ? 70 : -70));
            display.transform.rotation = Quaternion.Euler(0, angle, 0);
            if (page == 6) return;
            if (k.deleteKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame) Remove(selected);
            if (k.zKey.wasPressedThisFrame) UndoEdit();
            var mouse = point.ReadValue<Vector2>();
            if (mouse.x < 234 * Scale || mouse.x > Screen.width - 265 * Scale || mouse.y < 96 * Scale || mouse.y > Screen.height - 80 * Scale) return;
            var nodes = Yard.Sockets(Ship.Hull);
            Socket nearest = nodes.OrderBy(n => Vector2.Distance(mouse, view.WorldToScreenPoint(display.transform.TransformPoint(n.position)))).First();
            if (candidate == null)
            {
                if (click.WasPressedThisFrame() && Physics.Raycast(view.ScreenPointToRay(mouse), out var hit))
                {
                    var m = Ship.At(hit.collider.name);
                    if (m != null) { Inspect(m.socket); Notice = Catalog.Find(m.part).name + " · " + selected; }
                }
                return;
            }
            if (k.rKey.wasPressedThisFrame) Adjust(15, Vector3.zero);
            var delta = new Vector3((k.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (k.leftArrowKey.wasPressedThisFrame ? 1 : 0), 0,
                (k.upArrowKey.wasPressedThisFrame ? 1 : 0) - (k.downArrowKey.wasPressedThisFrame ? 1 : 0));
            Adjust(0, delta * .05f);
            float pixelDistance = Vector2.Distance(mouse, view.WorldToScreenPoint(display.transform.TransformPoint(nearest.position)));
            if (pixelDistance > 65 * Scale)
            {
                candidate.socket = ""; if (ghost) ghost.SetActive(false);
                Notice = "靠近青色连接点以预览安装"; return;
            }
            if (ghost) ghost.SetActive(true);
            string error = Preview(nearest.id); Notice = nearest.id + " · " + (error == "" ? "可吸附" : error);
            if (click.WasReleasedThisFrame()) Install();
        }
        public bool Launch(bool trial)
        {
            var errors = Yard.Problems(Ship, Store.Current); if (errors.Count > 0) { Notice = string.Join("\n", errors); return false; }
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
            if(page==6){Showroom();return;}
            if(page==2){InventoryScreen();return;}
            float leftWidth=page==5?300:page==0?218:245;
            Panel(new Rect(14,86,leftWidth,H-192));Heading(FacilityTitles[page]);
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
                    if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
                    { SelectPart(p.id); Event.current.Use(); }
                }
                if (Button("撤销编辑  Z")) UndoEdit();
            }
            else if (page == 1) Blueprints();
            else FacilityPanel();
            GUILayout.EndScrollView(); GUILayout.EndArea();
            Panel(new Rect(W - 260, 86, 246, H - 192)); detailScroll = GUILayout.BeginScrollView(detailScroll); Heading(Ship.name); GUILayout.Label(Yard.Stats(Ship, Store.Current).ToString());
            var errors = Yard.Problems(Ship, Store.Current); Heading(errors.Count == 0 ? "已就绪" : "出征预检"); GUILayout.Label(string.Join("\n", errors));
            if (page == 0)
            {
                foreach (var m in Ship.mounts.ToArray())
                    if (Button((selected == m.socket ? "◆ " : "") + m.socket + "  " + (Catalog.Find(m.part)?.name ?? m.part))) { Inspect(m.socket); }
                var pick = Ship.At(selected);
                if (pick != null)
                {
                    var detail=Catalog.Find(pick.part);
                    if(detail!=null){GUILayout.Label(detail.PreviewImage,GUILayout.Height(78));GUILayout.Label(detail.effect);}
                    GUILayout.BeginHorizontal();
                    if (Button("移动")) SelectPart(pick.part, pick); if (Button("拆卸")) Remove(selected);
                    GUILayout.EndHorizontal();
                    if (Button("切换涂装")) { history.Push(Ship.Copy()); pick.variant = 1 - pick.variant; Refresh(); }
                }
            }
            GUILayout.EndScrollView(); GUILayout.FlexibleSpace(); if (Button("试飞")) Launch(true); if (page != 5 && Button("虫洞导航")) OpenFacility(5); GUILayout.EndArea();
            Panel(new Rect(8, H - 82, W - 16, 74));
            GUILayout.Label(TutorialHint + "   " + Notice); GUILayout.Label("选部件后指向船架并松开左键安装   ·   Q/E 环视   R 旋转   方向键微调   Esc 取消"); GUILayout.EndArea();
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
