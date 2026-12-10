using UnityEngine;

namespace RiftRivet
{
    public partial class Expedition
    {
        static readonly Color Muted = new Color(.60f,.73f,.77f);
        static readonly Color Gain = new Color(.42f,.94f,.76f);
        static readonly Color Loss = new Color(1,.63f,.43f);
        int[] shownOffer;
        string shownEvent;
        float openedAt;
        GUIStyle choiceText;

        // These are the values consumed by the simulation and by the next-level preview.
        float SkillValue(int skill, int rank) => skill switch
        {
            0 => 1 + .2f * rank,
            1 => 1 - .08f * rank,
            2 => Stats.speed * (1 + .1f * rank),
            3 => Stats.regen + 2 * rank,
            4 => 2 + Stats.magnet + 4 * rank,
            5 => 8 + 8 * rank,
            6 => (2 + tier + rank) * depth,
            7 => Stats.scan + 6 * rank,
            _ => 0
        };
        float CurrentSkill(int skill) => SkillValue(skill, Effects.Levels[skill]);

        static readonly string[] Metric = { "武器伤害倍率", "护甲结算后承伤", "飞行速度", "每秒回能", "拾取半径", "单次维修", "每舰击破矿料", "探测半径" };
        static readonly string[] Units = { "×", "%", " m/s", " EU/s", " m", " HP", " 份", " m" };
        static readonly string[] SupplyTitles = { "紧急修补", "能源补给", "快速整备" };

        void Label(Rect area, string text, int size, Color tint, bool bold = false)
        {
            choiceText ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset() };
            choiceText.fontSize = size;
            choiceText.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            choiceText.normal.textColor = tint;
            GUI.Label(area, text, choiceText);
        }

        static void Fill(Rect rect, Color tint)
        {
            Color previous = GUI.color;
            GUI.color = previous * tint;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        void DrawBossAlert()
        {
            float elapsed = BossAlertDuration - bossAlert;
            float reveal = Mathf.SmoothStep(0, 1, Mathf.Min(elapsed / .22f, bossAlert / .28f));
            float width = W * reveal;
            float top = H * .37f;
            GUI.BeginGroup(new Rect((W-width)*.5f, top, width, 81));
            var red = new Color(.94f,.105f,.095f,.84f);
            Fill(new Rect(0,0,width,81), new Color(.15f,.009f,.016f,.92f));
            Fill(new Rect(0,0,width,3), red);
            Fill(new Rect(0,78,width,3), red);
            float inset = Mathf.Max(0, width*.5f-144);
            for (float x = elapsed*42 % 20; x < inset-10; x += 20)
            {
                Fill(new Rect(x,37,10,6),red);
                Fill(new Rect(width-x-10,37,10,6),red);
            }
            Label(new Rect(width*.5f-103,6,240,23), "W A R N I N G   /   敌舰接近", 15, new Color(1,.55f,.42f), true);
            Label(new Rect(width*.5f-103,27,270,45), region.boss + " 来袭", 28, Color.white, true);
            GUI.EndGroup();
        }

        void DrawDecision()
        {
            var choices = Effects.Choices;
            bool upgrade = choices.Length > 0;
            string activeEvent = upgrade ? null : EventPart;
            if (shownOffer != choices || shownEvent != activeEvent)
            {
                shownOffer = choices;
                shownEvent = activeEvent;
                openedAt = Time.unscaledTime;
            }
            float reveal = Mathf.SmoothStep(0, 1, (Time.unscaledTime - openedAt) / .28f);
            Fill(new Rect(0,0,W,H), new Color(.015f,.035f,.055f,.73f * reveal));
            const float width = 800;
            float height = upgrade || activeEvent == "gate" ? 316 : 358;
            var rect = new Rect((W-width)/2, (H-height)/2 + (1-reveal)*18, width, height);
            var original = GUI.color;
            GUI.color = new Color(original.r, original.g, original.b, original.a * reveal);
            GUI.BeginGroup(rect);
            BridgeStyle.DrawConsole(new Rect(0,0,width,height));
            BridgeStyle.Banner(new Rect(16,22,width-32,56),upgrade ? BridgeStyle.SceneArt.Cargo : BridgeStyle.SceneArt.Gate,
                upgrade ? "选择本次强化" : activeEvent == "gate" ? "发现撤离中继" : "发现可用主炮",
                upgrade ? "选择一项立即生效" : activeEvent == "gate" ? "启动后可从任一信标撤离" : "临时替换主炮，持续到本次远征结束");
            if (upgrade)
            {
                for (int i = 0; i < choices.Length; i++)
                    if (UpgradeCard(i, choices[i])) { ChooseSkill(choices[i]); break; }
            }
            else DrawEvent(activeEvent);
            GUI.EndGroup();
            GUI.color = original;
        }

        bool UpgradeCard(int column, int skill)
        {
            float x = 24 + column * 254;
            bool ranked = skill < RunEffects.Names.Length;
            string title = ranked ? RunEffects.Names[skill] : SupplyTitles[skill - RunEffects.Names.Length];
            var card = new Rect(x,88,244,208);
            bool hover = card.Contains(Event.current.mousePosition);
            Fill(card, hover ? new Color(.10f,.21f,.25f) : new Color(.065f,.13f,.16f));
            Fill(new Rect(x,88,244,2), hover ? DeckView.Cyan : new Color(.18f,.36f,.39f));
            Label(new Rect(x+15,99,210,32), title, 20, Color.white, true);
            string metric, before, after;
            if (ranked)
            {
                int rank = Effects.Levels[skill];
                metric = Metric[skill];
                float multiplier = skill == 1 ? 100 : 1;
                float current = SkillValue(skill,rank) * multiplier;
                float next = SkillValue(skill,rank+1) * multiplier;
                before = current.ToString("0.##") + Units[skill];
                string difference = (next-current).ToString("+0.##;-0.##");
                after = $"{next:0.##}{Units[skill]}";
                Label(new Rect(x+134,130,105,22), difference + Units[skill], 14, Gain, true);
                Label(new Rect(x+15,130,210,22), $"等级 {rank} → {rank+1}", 13, Muted);
            }
            else
            {
                int supply = skill - RunEffects.Names.Length;
                metric = supply == 0 ? "舰体耐久" : supply == 1 ? "当前能量" : "主炮 / 副炮 / 维修冷却";
                string unit = supply == 0 ? " HP" : " EU";
                before = supply == 2 ? Cooldowns() : (supply == 0 ? HP : Energy).ToString("0.#") + unit;
                after = supply == 2 ? "全部就绪" : (supply == 0 ? Mathf.Min(Stats.hp,HP+25) : Stats.energy).ToString("0.#") + unit;
                Label(new Rect(x+15,130,210,22), "即时补给", 13, Muted);
            }
            Label(new Rect(x+15,159,216,23), metric, 14, Muted);
            Label(new Rect(x+15,185,215,27), "当前   "+before, 15, Muted);
            Label(new Rect(x+15,211,215,32), "选择后   "+after, 18, Gain, true);
            return GUI.Button(new Rect(x+14,251,216,33), $"[{column+1}]  选择{title}");
        }

        string Cooldowns() => $"{Mathf.Max(0,mainWait):0.#} / {Mathf.Max(0,auxWait):0.#} / {Mathf.Max(0,skillWait):0.#} s";

        void DrawEvent(string id)
        {
            bool gate = id == "gate";
            Part current = gate ? null : Catalog.Find(Effects.Weapon("WEAPON"));
            Part next = gate ? null : Catalog.Find(id);
            if (!gate)
            {
                BridgeStyle.ItemBacking(new Rect(237,86,246,30),current.rarity);
                BridgeStyle.ItemBacking(new Rect(505,86,264,30),next.rarity);
            }
            Label(new Rect(244,86,236,30), gate ? "当前航线" : current.name, 18, Color.white, true);
            Label(new Rect(512,86,255,30), gate ? "启动后" : next.name, 18, DeckView.Cyan, true);
            Label(new Rect(32,88,195,25), gate ? "撤离路径" : "当前主炮 → 拟装主炮", 14, Muted);
            if (gate)
                CompareRow(0, "可用撤离点", extraGate ? 2 : 1, 2, " 处");
            else
            {
                CompareRow(0, "单发基础伤害", Power(current), Power(next), "");
                CompareRow(1, "每次发射弹数", current.pellets, next.pellets, " 发");
                CompareRow(2, "射程", current.range, next.range, " m");
                CompareRow(3, "标称射速", current.rate, next.rate, " 次/s");
                Fill(new Rect(30,240,740,1),new Color(.16f,.28f,.31f));
                Label(new Rect(34,243,196,42), "武器特性", 14, Muted);
                Label(new Rect(245,243,242,42), current.effect, 14, Color.white);
                Label(new Rect(515,243,250,42), next.effect, 14, Color.white);
            }
            float buttonsY = gate ? 254 : 296;
            if (GUI.Button(new Rect(246,buttonsY,244,39), gate ? "[Esc]  绕过中继" : "[Esc]  保留当前主炮")) ResolveEvent(false);
            if (GUI.Button(new Rect(502,buttonsY,268,39), gate ? "[Enter]  启动中继" : "[Enter]  临时替换主炮")) ResolveEvent(true);
        }

        void CompareRow(int row, string metric, float before, float after, string unit)
        {
            float y = 124 + row * 29;
            Fill(new Rect(30,y,740,1),new Color(.16f,.28f,.31f));
            Label(new Rect(34,y,200,28), metric, 14, Muted);
            Label(new Rect(245,y,205,28), before.ToString("0.##")+unit, 15, Color.white);
            float delta = after - before;
            string change = Mathf.Abs(delta) < .005f ? "持平" : delta.ToString("+0.##;-0.##");
            Label(new Rect(515,y,250,28), $"{after:0.##}{unit}   ({change})", 15, delta > 0 ? Gain : delta < 0 ? Loss : Muted, true);
        }
    }
}
