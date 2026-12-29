using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Likhtarnyk
{
    public sealed class Hud
    {
        sealed class Slot
        {
            public GameObject root;
            public Image icon, frame;
            public Text level;
        }

        sealed class Spell
        {
            public GameObject root;
            public Image ring;
            public Text stacks;
        }

        readonly UiKit ui;
        readonly RectTransform root;
        readonly Image xpBar, hpBar, hpTrail, dashBar, bossBar, hurt;
        readonly Text level, timer, timerNote, hp, kills, coins, bossName, headline, subline;
        readonly GameObject bossRoot, dashRoot;
        readonly CanvasGroup announce;
        readonly List<Slot> weaponSlots = new List<Slot>();
        readonly List<Slot> passiveSlots = new List<Slot>();
        readonly Image[] pips = new Image[6];
        readonly GameObject glowRow;
        readonly Image glowBar, glowIcon, beaconArrow;
        readonly RectTransform strayPointer;
        readonly RectTransform beaconPointer, bossPointer, gatePointer;
        readonly Image gateArrow, gateSign, frost, flash;
        readonly Text gateText;
        readonly GameObject gateRow;
        readonly Spell[] spells = new Spell[Debuffs.All.Length];
        readonly RectTransform spellRow;
        readonly Queue<(string, string)> queue = new Queue<(string, string)>();
        bool quiet;
        float announceAge = 99f, shownHp = 1f, hurtShown, flashLeft;

        public Hud(UiKit ui, Transform canvas)
        {
            this.ui = ui;
            root = ui.Group(canvas, "HUD");
            hurt = ui.Fill(root, "Hurt", new Color(0.7f, 0.02f, 0.02f, 0f));
            frost = ui.Fill(root, "Frost", Color.clear);

            var xpBack = ui.Bar(root, "XP Back", UiKit.TopLeft, Vector2.zero, new Vector2(0f, 14f), new Color(0f, 0f, 0f, 0.6f));
            xpBack.rectTransform.anchorMax = Vector2.one;
            xpBar = ui.Fill(xpBack.transform, "XP", UiKit.Gold);
            xpBar.rectTransform.pivot = new Vector2(0f, 0.5f);

            timer = UiKit.Shadowed(ui.Label(root, "Timer", "", 62, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -24f), new Vector2(500f, 70f), UiKit.Cream, true));
            timerNote = UiKit.Shadowed(ui.Label(root, "Timer Note", "", 26, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -92f), new Vector2(500f, 32f), UiKit.Muted));

            ui.Icon(root, "Heart", ui.art.heart, UiKit.TopLeft, new Vector2(30f, -34f), new Vector2(46f, 46f), Color.white);
            var hpBack = ui.Bar(root, "HP Back", UiKit.TopLeft, new Vector2(88f, -42f), new Vector2(340f, 28f), new Color(0f, 0f, 0f, 0.65f));
            hpTrail = Sub(hpBack, new Color(1f, 0.85f, 0.7f, 0.8f));
            hpBar = Sub(hpBack, UiKit.Red);
            hp = UiKit.Shadowed(ui.Label(hpBack.transform, "HP", "", 22, TextAnchor.MiddleCenter, UiKit.Center, Vector2.zero, new Vector2(340f, 28f), UiKit.Cream, true));
            var dashBack = ui.Bar(root, "Dash Back", UiKit.TopLeft, new Vector2(88f, -76f), new Vector2(340f, 8f), new Color(0f, 0f, 0f, 0.55f));
            dashRoot = dashBack.gameObject;
            dashBar = Sub(dashBack, UiKit.Cream);
            level = UiKit.Shadowed(ui.Label(root, "Level", "", 28, TextAnchor.MiddleLeft, UiKit.TopLeft, new Vector2(444f, -38f), new Vector2(260f, 36f), UiKit.Gold, true));

            for (int i = 0; i < Defs.Weapons.Length; i++) weaponSlots.Add(NewSlot(i, -100f, 58f));
            for (int i = 0; i < Defs.Passives.Length; i++) passiveSlots.Add(NewSlot(i, -170f, 48f));

            kills = Counter(ui.art.skull, 0);
            coins = Counter(ui.art.coinIcon, 1);
            // Шість ліхтарів замість числа: видно, який догорає і який гасять.
            for (int i = 0; i < pips.Length; i++) pips[i] = ui.Icon(root, "Pip", ui.art.lantern, UiKit.TopRight, new Vector2(-30f - (pips.Length - 1 - i) * 38f, -126f), new Vector2(38f, 38f), Color.white);
            glowRow = ui.Box(root, "Glow", UiKit.TopRight, new Vector2(-30f, -218f), new Vector2(330f, 40f)).gameObject;
            glowIcon = ui.Icon(glowRow.transform, "Icon", ui.art.emberIcon, UiKit.Right, Vector2.zero, new Vector2(42f, 42f), Color.white);
            var glowBack = ui.Bar(glowRow.transform, "Back", UiKit.Right, new Vector2(-52f, 0f), new Vector2(190f, 16f), new Color(0f, 0f, 0f, 0.6f));
            glowBar = Sub(glowBack, UiKit.Gold);
            gateRow = ui.Box(root, "Gate", UiKit.TopRight, new Vector2(-30f, -172f), new Vector2(330f, 38f)).gameObject;
            gateSign = ui.Icon(gateRow.transform, "Icon", ui.art.gateIcon, UiKit.Right, Vector2.zero, new Vector2(38f, 38f), Color.white);
            gateText = UiKit.Shadowed(ui.Label(gateRow.transform, "Text", "", 28, TextAnchor.MiddleRight, UiKit.Right, new Vector2(-50f, 0f), new Vector2(280f, 38f), UiKit.Cream, true));

            // Чари — внизу посередині, де їх видно краєм ока.
            spellRow = ui.Box(root, "Spells", UiKit.Bottom, new Vector2(0f, 34f), new Vector2(560f, 104f));
            foreach (var def in Debuffs.All) spells[(int)def.id] = NewSpell(def);

            bossRoot = ui.Box(root, "Boss", UiKit.Top, new Vector2(0f, -132f), new Vector2(760f, 60f)).gameObject;
            bossName = UiKit.Shadowed(ui.Label(bossRoot.transform, "Name", "", 30, TextAnchor.UpperCenter, UiKit.Top, Vector2.zero, new Vector2(760f, 36f), new Color(1f, 0.7f, 0.6f), true));
            var bossBack = ui.Bar(bossRoot.transform, "Back", UiKit.Top, new Vector2(0f, -38f), new Vector2(760f, 16f), new Color(0f, 0f, 0f, 0.65f));
            bossBar = Sub(bossBack, new Color(0.9f, 0.25f, 0.2f));

            var announceBox = ui.Box(root, "Announce", UiKit.Top, new Vector2(0f, -250f), new Vector2(1500f, 150f));
            announce = announceBox.gameObject.AddComponent<CanvasGroup>();
            announce.alpha = 0f;
            headline = UiKit.Shadowed(ui.Label(announceBox, "Headline", "", 66, TextAnchor.UpperCenter, UiKit.Top, Vector2.zero, new Vector2(1500f, 80f), UiKit.Gold, true));
            subline = UiKit.Shadowed(ui.Label(announceBox, "Subline", "", 32, TextAnchor.UpperCenter, UiKit.Top, new Vector2(0f, -82f), new Vector2(1500f, 40f), UiKit.Cream));

            beaconPointer = Pointer("Beacon Pointer", new Color(1f, 0.8f, 0.4f, 0.75f), ui.art.lantern);
            bossPointer = Pointer("Boss Pointer", new Color(1f, 0.3f, 0.25f, 0.95f), ui.art.skull);
            gatePointer = Pointer("Gate Pointer", Color.white, ui.art.gateIcon);
            strayPointer = Pointer("Stray Pointer", new Color(0.55f, 0.95f, 1f, 0.95f), ui.art.heart);
            beaconArrow = beaconPointer.GetChild(0).GetComponent<Image>();
            gateArrow = gatePointer.GetChild(0).GetComponent<Image>();
            flash = ui.Fill(root, "Flash", Color.clear);
        }

        public void SetVisible(bool visible) => root.gameObject.SetActive(visible);

        /// <summary>Масштаб лише для HUD: меню лишаються у своєму розмірі.</summary>
        public void SetScale(float scale)
        {
            float half = 0.5f / scale;
            root.localScale = Vector3.one * scale;
            root.anchorMin = Vector2.one * (0.5f - half);
            root.anchorMax = Vector2.one * (0.5f + half);
            root.offsetMin = root.offsetMax = Vector2.zero;
        }

        public void Reset(Run run)
        {
            queue.Clear();
            announceAge = 99f;
            announce.alpha = 0f;
            shownHp = 1f;
            hurtShown = 0f;
            flashLeft = 0f;
            flash.color = frost.color = Color.clear;
            gateRow.SetActive(run.gate != null);
            glowRow.SetActive(run.rules.HasStory);
            dashRoot.SetActive(!run.rules.noDash);
            for (int i = 0; i < weaponSlots.Count; i++) weaponSlots[i].root.SetActive(run.rules.IsEndless || i < run.rules.weaponSlots);
            for (int i = 0; i < passiveSlots.Count; i++) passiveSlots[i].root.SetActive(run.rules.IsEndless || i < run.rules.passiveSlots);
        }

        public void Announce(string title, string text) => queue.Enqueue((L.T(title), L.T(text)));

        /// <summary>Спалах на весь екран: перехід між світами.</summary>
        public void Flash(Color color)
        {
            // Приглушений колір: повна яскравість різала б очі серед ночі.
            flash.color = color / color.maxColorComponent * 0.42f;
            flashLeft = 1f;
            queue.Clear(); // оголошення зі старого світу вже ні до чого
            announceAge = 99f;
        }

        /// <summary>Ховає повідомлення, поки поверх гри відкрито інший екран.</summary>
        public void SetQuiet(bool value)
        {
            quiet = value;
            announce.gameObject.SetActive(!quiet);
        }

        public void Refresh(Run run, Camera camera, float dt)
        {
            var stats = run.Stats;
            float health = run.hero.Hp / stats.maxHp;
            shownHp = health > shownHp ? health : Mathf.MoveTowards(shownHp, health, dt * 0.5f);
            UiKit.SetFill(hpBar, health);
            UiKit.SetFill(hpTrail, shownHp);
            hp.text = $"{Mathf.CeilToInt(run.hero.Hp)} / {Mathf.RoundToInt(stats.maxHp)}";
            UiKit.SetFill(dashBar, run.hero.DashCharge);
            dashBar.color = run.hero.DashCharge >= 1f ? UiKit.Cream : new Color(0.6f, 0.6f, 0.65f, 0.8f);
            UiKit.SetFill(xpBar, (float)run.Xp / run.XpNeeded);
            level.text = L.F("Рівень {0}", run.Level);
            float danger = health < 0.3f && run.Outcome == Outcome.None ? 0.03f + 0.02f * Mathf.Sin(Time.time * 6f) : 0f;
            // Після смерті герой уже не оновлюється, тож спалах гасне тут.
            hurtShown = run.Outcome == Outcome.None ? run.hero.HurtFlash : Mathf.Max(0f, hurtShown - dt * 1.5f);
            hurt.color = new Color(0.7f, 0.02f, 0.02f, quiet ? 0f : hurtShown * (Options.Active.flashes ? 0.11f : 0.03f) + danger);

            timer.text = run.director.ClockText;
            timerNote.text = run.director.GoalText;
            kills.text = run.Kills.ToString();
            coins.text = run.Coins.ToString();
            RefreshLanterns(run);
            RefreshGate(run);
            RefreshSpells(run, dt);

            for (int i = 0; i < weaponSlots.Count; i++)
            {
                if (i >= run.loadout.WeaponOrder.Count) { SetSlot(weaponSlots[i], null, "", false); continue; }
                var id = run.loadout.WeaponOrder[i];
                bool evolved = run.loadout.IsEvolved(id);
                SetSlot(weaponSlots[i], ui.art.weaponIcons[(int)id], evolved && !run.rules.unlimitedLevels ? "" : run.loadout.Weapon(id).ToString(), evolved);
            }
            for (int i = 0; i < passiveSlots.Count; i++)
            {
                if (i >= run.loadout.PassiveOrder.Count) { SetSlot(passiveSlots[i], null, "", false); continue; }
                var id = run.loadout.PassiveOrder[i];
                SetSlot(passiveSlots[i], ui.art.passiveIcons[(int)id], run.loadout.Passive(id).ToString(), false);
            }

            var boss = run.enemies.Boss;
            bossRoot.SetActive(boss != null);
            if (boss != null)
            {
                int others = run.enemies.Bosses.Count - 1;
                bossName.text = others > 0 ? $"{boss.def.name} (+{others})" : boss.def.name;
                UiKit.SetFill(bossBar, boss.hp / boss.maxHp);
            }
            Point(bossPointer, boss?.position, camera, run);
            bool gateReady = run.gate != null && run.gate.IsUsable;
            Point(gatePointer, gateReady ? run.gate.Position : (Vector3?)null, camera, run);
            // Спершу той, що гасне, далі незасвічений. Без потреби в сяйві стрілка мовчить, коли кличе брама.
            var weak = NearestWeak(run);
            beaconArrow.color = weak.HasValue ? new Color(1f, 0.45f, 0.25f, 0.95f) : new Color(1f, 0.8f, 0.4f, 0.75f);
            bool calm = run.beacons.Kindled || (gateReady && !run.rules.HasStory);
            Point(beaconPointer, weak ?? (calm ? null : NearestUnlit(run)), camera, run);
            Point(strayPointer, run.strays.IsFollowing ? null : run.strays.Position, camera, run);
            TickAnnounce(dt);
        }

        void RefreshLanterns(Run run)
        {
            for (int i = 0; i < pips.Length; i++)
            {
                var beacon = run.beacons.All[i];
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 10f);
                pips[i].color = !beacon.lit ? new Color(0.5f, 0.5f, 0.65f, 0.55f)
                    : beacon.NeedsHelp && !run.beacons.Kindled ? Color.Lerp(new Color(1f, 0.35f, 0.25f, 0.55f), new Color(1f, 0.7f, 0.5f, 1f), pulse)
                    : new Color(1f, 1f, 1f, 0.55f + 0.45f * beacon.fuel);
            }
            if (!run.rules.HasStory) return;
            glowRow.SetActive(run.Outcome == Outcome.None && !run.director.FinalBattle);
            UiKit.SetFill(glowBar, run.beacons.Kindled ? 1f : run.beacons.Glow);
            glowIcon.color = run.beacons.Kindled ? Color.white : new Color(0.75f, 0.7f, 0.75f, 0.55f);
        }

        static Vector3? NearestWeak(Run run)
        {
            if (run.beacons.Kindled || run.Outcome != Outcome.None || !run.rules.HasStory) return null;
            Vector3? best = null;
            float bestDistance = float.MaxValue;
            foreach (var beacon in run.beacons.All)
            {
                float distance = Vector3.Distance(beacon.position, run.hero.Position);
                if (!beacon.NeedsHelp || distance > bestDistance) continue;
                bestDistance = distance;
                best = beacon.position;
            }
            return best;
        }

        void RefreshGate(Run run)
        {
            if (run.gate == null) return;
            var tint = Tint(run.gate.Destination);
            bool boss = run.gate.IsHeld;
            gateRow.SetActive(run.Outcome == Outcome.None && !run.director.FinalBattle);
            gateSign.color = run.gate.IsOpen ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            gateText.text = boss ? L.T("Бос тримає браму")
                : run.gate.IsOpen ? Biomes.Of(run.gate.Destination).name
                : L.F("Брама: {0} з {1}", Mathf.Min(run.beacons.LitCount, run.gate.Need), run.gate.Need);
            gateText.color = boss ? new Color(1f, 0.7f, 0.6f) : run.gate.IsOpen ? tint : UiKit.Muted;
            gateArrow.color = tint;
        }

        static Color Tint(BiomeId biome)
        {
            var color = Gate.Colors[(int)biome];
            color = Color.Lerp(Color.white, color / color.maxColorComponent, 0.6f);
            color.a = 0.95f;
            return color;
        }

        void RefreshSpells(Run run, float dt)
        {
            var debuffs = run.hero.debuffs;
            int count = 0;
            for (int i = 0; i < spells.Length; i++)
                if (debuffs.Has((DebuffId)i)) count++;
            int shown = 0;
            for (int i = 0; i < spells.Length; i++)
            {
                var id = (DebuffId)i;
                bool active = debuffs.Has(id) && run.Outcome == Outcome.None;
                spells[i].root.SetActive(active);
                if (!active) continue;
                ((RectTransform)spells[i].root.transform).anchoredPosition = new Vector2((shown++ - (count - 1) / 2f) * 108f, 0f);
                spells[i].ring.fillAmount = debuffs.Fraction(id);
                spells[i].stacks.text = debuffs.Stacks(id) > 1 ? debuffs.Stacks(id).ToString() : "";
            }
            bool frozen = debuffs.IsFrozen && run.Outcome == Outcome.None;
            float cold = frozen ? 0.2f : 0.012f * debuffs.Stacks(DebuffId.Chill);
            frost.color = Color.Lerp(frost.color, new Color(0.55f, 0.85f, 1f, quiet ? 0f : cold), 1f - Mathf.Exp(-9f * dt));

            if (flashLeft <= 0f) return;
            flashLeft = Mathf.Max(0f, flashLeft - dt * 1.4f);
            var color = flash.color;
            color.a = flashLeft * flashLeft * (Options.Active.flashes ? 1f : 0.55f);
            flash.color = color;
        }

        Spell NewSpell(DebuffDef def)
        {
            var box = ui.Box(spellRow, def.id.ToString(), UiKit.Bottom, Vector2.zero, new Vector2(100f, 104f));
            ui.Icon(box, "Back", ui.art.circle, UiKit.Top, Vector2.zero, new Vector2(72f, 72f), new Color(0f, 0f, 0f, 0.55f));
            var ring = ui.Icon(box, "Ring", ui.art.circle, UiKit.Top, Vector2.zero, new Vector2(72f, 72f), new Color(def.color.r, def.color.g, def.color.b, 0.55f));
            ring.type = Image.Type.Filled;
            ring.fillMethod = Image.FillMethod.Radial360;
            ring.fillOrigin = (int)Image.Origin360.Top;
            ui.Icon(box, "Icon", ui.art.debuffIcons[(int)def.id], UiKit.Top, new Vector2(0f, -9f), new Vector2(54f, 54f), Color.white);
            var stacks = UiKit.Shadowed(ui.Label(box, "Stacks", "", 26, TextAnchor.LowerRight, UiKit.TopRight, new Vector2(-8f, -44f), new Vector2(40f, 30f), UiKit.Cream, true));
            UiKit.Shadowed(ui.Label(box, "Name", def.name, 22, TextAnchor.LowerCenter, UiKit.Bottom, Vector2.zero, new Vector2(104f, 28f), Color.Lerp(def.color, Color.white, 0.35f), true));
            box.gameObject.SetActive(false);
            return new Spell { root = box.gameObject, ring = ring, stacks = stacks };
        }

        static Vector3? NearestUnlit(Run run)
        {
            Vector3? best = null;
            float bestDistance = float.MaxValue;
            foreach (var beacon in run.beacons.All)
            {
                float distance = Vector3.Distance(beacon.position, run.hero.Position);
                if (beacon.lit || distance > bestDistance) continue;
                bestDistance = distance;
                best = beacon.position;
            }
            return run.Outcome == Outcome.None ? best : null;
        }

        /// <summary>Стрілка на краю екрана, якщо ціль не видно.</summary>
        void Point(RectTransform pointer, Vector3? target, Camera camera, Run run)
        {
            if (!Options.Active.pointers) target = null;
            var view = target.HasValue ? camera.WorldToViewportPoint(target.Value + Vector3.up) : new Vector3(0.5f, 0.5f, 1f);
            bool visible = view.z > 0f && view.x > 0.03f && view.x < 0.97f && view.y > 0.04f && view.y < 0.93f;
            pointer.gameObject.SetActive(target.HasValue && !visible);
            if (!target.HasValue || visible) return;

            var to = target.Value - run.hero.Position;
            var direction = new Vector2(to.x, to.z).normalized;
            var half = root.rect.size / 2f - new Vector2(80f, 80f);
            float scale = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(direction.x)), half.y / Mathf.Max(0.001f, Mathf.Abs(direction.y)));
            var position = direction * scale;
            // Не заходити під панелі у верхній частині екрана.
            position.y = Mathf.Min(position.y, half.y - 200f);
            pointer.anchoredPosition = position;
            pointer.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        }

        void TickAnnounce(float dt)
        {
            const float life = 2.8f;
            announceAge += dt;
            if (queue.Count > 0 && announceAge > (announceAge < life ? 2.1f : 0f))
            {
                (headline.text, subline.text) = queue.Dequeue();
                announceAge = 0f;
            }
            announce.alpha = Mathf.Clamp01(announceAge * 6f) * Mathf.Clamp01((life - announceAge) * 2.5f);
            announce.transform.localScale = Vector3.one * (1f + 0.12f * Mathf.Clamp01(1f - announceAge * 5f));
        }

        Image Sub(Image back, Color color)
        {
            var fill = ui.Fill(back.transform, "Fill", color);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.offsetMin = new Vector2(3f, 3f);
            fill.rectTransform.offsetMax = new Vector2(-3f, -3f);
            return fill;
        }

        Slot NewSlot(int index, float y, float size)
        {
            var frame = ui.Panel(root, "Slot", UiKit.TopLeft, new Vector2(30f + index * (size + 10f), y), new Vector2(size, size), new Color(0f, 0f, 0f, 0.5f));
            var icon = ui.Icon(frame.transform, "Icon", null, UiKit.Center, Vector2.zero, new Vector2(size - 10f, size - 10f), Color.white);
            var text = ui.Label(frame.transform, "Level", "", 20, TextAnchor.LowerRight, UiKit.BottomRight, new Vector2(-4f, 0f), new Vector2(50f, 24f), UiKit.Cream, true);
            UiKit.Shadowed(text);
            return new Slot { root = frame.gameObject, frame = frame, icon = icon, level = text };
        }

        static void SetSlot(Slot slot, Sprite sprite, string level, bool evolved)
        {
            slot.icon.enabled = sprite;
            slot.icon.sprite = sprite;
            slot.level.text = level;
            slot.frame.color = evolved ? new Color(0.75f, 0.5f, 0.12f, 0.9f) : new Color(0f, 0f, 0f, sprite ? 0.55f : 0.25f);
        }

        Text Counter(Sprite sprite, int row)
        {
            float y = -34f - row * 46f;
            ui.Icon(root, "Icon", sprite, UiKit.TopRight, new Vector2(-30f, y), new Vector2(38f, 38f), Color.white);
            return UiKit.Shadowed(ui.Label(root, "Counter", "", 32, TextAnchor.MiddleRight, UiKit.TopRight, new Vector2(-80f, y), new Vector2(240f, 38f), UiKit.Cream, true));
        }

        RectTransform Pointer(string name, Color color, Sprite icon)
        {
            var box = ui.Box(root, name, UiKit.Center, Vector2.zero, new Vector2(84f, 84f));
            ui.Icon(box, "Arrow", ui.art.pointer, UiKit.Center, Vector2.zero, new Vector2(84f, 84f), color);
            ui.Icon(box, "Icon", icon, UiKit.Center, Vector2.zero, new Vector2(34f, 34f), Color.white);
            return box;
        }
    }
}
