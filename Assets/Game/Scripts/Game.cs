using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Likhtarnyk
{
    public enum GameState { Menu, Tavern, Playing, Choosing, Paused, Results }

    /// <summary>Точка входу: стани гри, екрани, збереження. Сама ніч живе в Run.</summary>
    public sealed class Game : MonoBehaviour
    {
        public Art art;
        public CameraRig cameraRig;
        public Atmosphere atmosphere;
        public AudioHub audioHub;
        public UnityEngine.Rendering.Volume volume;

        /// <summary>Показується в меню та наприкінці історії.</summary>
        public const string MadeWithAi = "Гру створено за допомогою штучного інтелекту";

        GameInput input;
        UiKit ui;
        Hud hud;
        TouchControls touch;
        float rumbleLeft;
        MenuScreen menu;
        TavernScreen tavernScreen;
        ExpeditionScreen expedition;
        MealScreen meals;
        HeroScreen heroes;
        BestiaryScreen bestiary;
        ShopScreen shop;
        ChallengeScreen challenges;
        SettingsScreen settings;
        LevelUpScreen levelUp;
        PauseScreen pause;
        ResultScreen results;
        StoryScreen memory, ending;
        LanguageScreen languages;
        /// <summary>Куди веде кінець фіналу: до підсумків або в шинок.</summary>
        Action afterEnding;
        Screen[] screens;
        Camera view;
        List<Offer> offers;
        float finishedFor;
        bool banked;
        bool bankedRecord;
        RunRules rules = RunRules.Night(0);
        Text fps;
        float fpsTime;
        int fpsFrames;

        GameState state;
        int playingSince, tavernSince;
        /// <summary>Хто з гостей уже озвався за ці відвідини. Не в Tavern, бо зі зміною героя він будується заново.</summary>
        readonly HashSet<string> spoke = new HashSet<string>();

        public GameState State
        {
            get => state;
            private set
            {
                // Кнопка A і запускає ніч, і робить ривок: одне натискання не має робити обидва.
                if (value == GameState.Playing && state != value) playingSince = Time.frameCount;
                state = value;
            }
        }
        public Run Run { get; private set; }
        /// <summary>Шинок існує, лише поки герой у ньому.</summary>
        public Tavern Tavern { get; private set; }
        public Camera View => view;
        /// <summary>Світи, вперше відвідані щойно закінченої ночі.</summary>
        public string FoundWorlds { get; private set; } = "";
        public SaveData Save { get; private set; }
        public HeroId SelectedHero { get; private set; }
        public GameInput Input => input;
        /// <summary>Монети за щойно виконаний виклик; 0, якщо нагороди немає.</summary>
        public int ChallengeReward { get; private set; }
        public Canvas Canvas { get; private set; }
        public IReadOnlyList<Offer> Offers => offers;
        /// <summary>Остання перемога відкрила темнішу ніч.</summary>
        public bool OpenedDarkness { get; private set; }

        /// <summary>Замість гравця керує бот (автотести).</summary>
        public Func<Run, HeroCommand> Pilot { get; set; }
        /// <summary>Зерно для наступної ночі; null — випадкове.</summary>
        public int? NextSeed { get; set; }

        void Awake()
        {
            Save = SaveData.Load();
            SelectedHero = (HeroId)Save.hero;
            L.Load(art.strings.text);
            L.Use(Save.options.language);
            input = new GameInput();
            input.SchemeChanged += OnSchemeChanged;
            view = cameraRig.GetComponent<Camera>();
            audioHub.Init(art);
            BuildUi();
            ApplySettings();
            atmosphere.Snap(BiomeId.Forest);
        }

        void Start()
        {
            OpenMenu();
            // Перший запуск: спершу мова, далі меню. Хто вже грав, того не турбуємо.
            if (Save.options.language == "" && Save.nights == 0) OpenLanguages();
        }

        void OnDestroy()
        {
            StopRumble();
            input.Dispose();
            Time.timeScale = 1f;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && State == GameState.Playing && Pilot == null && !Application.isEditor && Save.options.pauseInBackground) Pause();
        }

        void BuildUi()
        {
            Canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)).GetComponent<Canvas>();
            Canvas.transform.SetParent(transform, false);
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = Canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            // Панелі завжди вміщаються: і на широкому телефоні, і на майже квадратному планшеті.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            if (!EventSystem.current)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
                var module = events.GetComponent<InputSystemUIInputModule>();
                module.AssignDefaultActions();
                module.deselectOnBackgroundClick = false;
            }

            ui = new UiKit(art) { onClick = () => audioHub.Play(Sound.Click, 0.6f) };
            var root = Canvas.transform;
            hud = new Hud(ui, SafeArea(root));
            hud.SetVisible(false);
            touch = new TouchControls(ui, SafeArea(root));
            touch.SetVisible(false);
            menu = new MenuScreen(this, ui, root);
            tavernScreen = new TavernScreen(this, ui, SafeArea(root));
            expedition = new ExpeditionScreen(this, ui, root);
            meals = new MealScreen(this, ui, root);
            heroes = new HeroScreen(this, ui, root);
            bestiary = new BestiaryScreen(this, ui, root);
            shop = new ShopScreen(this, ui, root);
            challenges = new ChallengeScreen(this, ui, root);
            settings = new SettingsScreen(this, ui, root);
            levelUp = new LevelUpScreen(this, ui, root);
            pause = new PauseScreen(this, ui, root);
            results = new ResultScreen(this, ui, root);
            memory = new StoryScreen(this, ui, root, "Memory", 1, "");
            ending = new StoryScreen(this, ui, root, "Ending", Biomes.All.Length, MadeWithAi);
            languages = new LanguageScreen(this, ui, root);
            fps = UiKit.Shadowed(ui.Label(root, "FPS", "", 24, TextAnchor.LowerRight, UiKit.BottomRight, new Vector2(-16f, 10f), new Vector2(200f, 30f), UiKit.Muted));
            screens = new Screen[] { menu, tavernScreen, expedition, meals, heroes, bestiary, shop, challenges, settings, levelUp, pause, results, memory, ending, languages };
        }

        /// <summary>Частина екрана без вирізів і заокруглень телефона.</summary>
        RectTransform SafeArea(Transform root)
        {
            var area = ui.Group(root, "Safe Area");
            var safe = UnityEngine.Screen.safeArea;
            float width = Mathf.Max(1, UnityEngine.Screen.width), height = Mathf.Max(1, UnityEngine.Screen.height);
            if (safe.width > 0f && safe.width <= width && safe.height <= height)
            {
                area.anchorMin = new Vector2(safe.xMin / width, safe.yMin / height);
                area.anchorMax = new Vector2(safe.xMax / width, safe.yMax / height);
            }
            return area;
        }

        // ---------- Мова ----------

        public void OpenLanguages()
        {
            ShowOnly(languages);
            languages.Show();
        }

        public void ChooseLanguage(string code)
        {
            Save.options.language = code;
            L.Use(code);
            Save.Save();
            RebuildUi();
        }

        public void NextLanguage()
        {
            StepLanguage(1);
            menu.FocusLanguage();
        }

        public void StepLanguage(int step)
        {
            ChooseLanguage(L.All[(L.IndexOf(L.Current.code) + step + L.All.Length) % L.All.Length].code);
        }

        /// <summary>Будує інтерфейс заново іншою мовою, лишаючись на тому самому екрані.</summary>
        void RebuildUi()
        {
            bool inSettings = settings.Visible;
            int tab = settings.CurrentTab;
            Canvas.gameObject.SetActive(false);
            Destroy(Canvas.gameObject);
            BuildUi();
            ApplySettings();
            hud.Reset(Run);
            hud.SetVisible(State != GameState.Menu && State != GameState.Tavern);
            Run.Announce = hud.Announce;
            Run.Flash = hud.Flash;
            if (!inSettings) { OpenMenu(); return; }
            OpenSettings();
            settings.Open(tab);
            settings.FocusLanguage();
        }

        // ---------- Пристрій ----------

        void OnSchemeChanged()
        {
            UiKit.ShowFocus = input.Scheme != ControlScheme.Touch;
            Cursor.visible = input.Scheme == ControlScheme.Keyboard;
            if (!UiKit.ShowFocus) EventSystem.current.SetSelectedGameObject(null);
            if (input.Scheme != ControlScheme.Gamepad) StopRumble();
            hud.SetScale(HudScale);
            foreach (var screen in screens) screen.RefreshPrompts();
        }

        /// <summary>На телефоні панелі трохи більші, бо екран малий.</summary>
        float HudScale => Save.options.hudScale * (input.Scheme == ControlScheme.Touch ? 1.15f : 1f);

        void Rumble(float power)
        {
            if (!Save.options.rumble || input.Scheme != ControlScheme.Gamepad || Gamepad.current == null) return;
            Gamepad.current.SetMotorSpeeds(power * 0.5f, power * 0.8f);
            rumbleLeft = 0.12f + power * 0.15f;
        }

        void StopRumble()
        {
            rumbleLeft = 0f;
            Gamepad.current?.SetMotorSpeeds(0f, 0f);
        }

        // ---------- Екрани ----------

        void ShowOnly(Screen screen)
        {
            foreach (var other in screens)
                if (other != screen) other.Hide();
        }

        public void OpenMenu()
        {
            LeaveTavern();
            rules = NightRules();
            if (State != GameState.Menu || Run == null) PrepareRun();
            State = GameState.Menu;
            Time.timeScale = 1f;
            hud.SetVisible(false);
            ShowOnly(menu);
            menu.Show();
            audioHub.PlayMusic(Track.Menu);
        }

        public void OpenShop() => OpenOver(shop);
        public void OpenChallenges() => OpenOver(challenges);

        // ---------- Шинок ----------

        /// <summary>Спершу те, чого ще не розповіли жарини, і лише тоді шинок.</summary>
        public void OpenTavern()
        {
            Recall(() =>
            {
                if (Save.EndingDue) ShowEnding(EnterTavern);
                else EnterTavern();
            });
        }

        /// <summary>Показує всі непоказані спогади поспіль. Кожен зараховується, коли його догорнули.</summary>
        void Recall(Action then)
        {
            if (Save.memories >= Save.EmberCount) { then(); return; }
            ShowOnly(memory);
            hud.SetVisible(false);
            memory.Show(new[] { Tales.Memories[Save.memories] }, () =>
            {
                Save.memories++;
                Save.Save();
                Recall(then);
            });
        }

        void ShowEnding(Action then)
        {
            afterEnding = then;
            audioHub.PlayMusic(Track.Dawn);
            ShowOnly(ending);
            hud.SetVisible(false);
            ending.Show(Tales.Ending(Save.rescued), CloseEnding);
        }

        public void CloseEnding()
        {
            Save.endingSeen = true;
            Save.Save();
            afterEnding();
        }

        void EnterTavern()
        {
            Run last = Save.nights > 0 && State == GameState.Results ? Run : null;
            // Неоплаченим героєм можна милуватися в меню, але не ходити.
            if (!Save.heroes[(int)SelectedHero]) SelectedHero = (HeroId)Save.hero;
            LeaveTavern();
            Tavern = new Tavern(art, audioHub, SelectedHero, Save.rescued, Save.finished, transform);
            Run.root.gameObject.SetActive(false);
            State = GameState.Tavern;
            Time.timeScale = 1f;
            StopRumble();
            hud.SetVisible(false);
            ShowTavern();
            spoke.Clear();
            tavernScreen.Say(Tales.Welcome(Save, last, SelectedHero));
            if (Save.discussed < Save.memories || Save.finished && !Save.epilogue)
            {
                Save.discussed = Save.memories;
                Save.epilogue = Save.finished;
                Save.Save();
            }
            audioHub.PlayMusic(Track.Tavern);
            audioHub.Play(Sound.Door, 0.7f);
            cameraRig.Snap(Tavern.CameraFocus(view.aspect), CameraMode.Tavern);
            atmosphere.Snap(BiomeId.Forest, true);
        }

        void LeaveTavern()
        {
            Tavern?.Destroy();
            Tavern = null;
            if (Run != null) Run.root.gameObject.SetActive(true);
        }

        void ShowTavern()
        {
            tavernSince = Time.frameCount;
            ShowOnly(tavernScreen);
            tavernScreen.Show();
        }

        /// <summary>Відкриває екран і не дає тому самому натисканню щось у ньому обрати.</summary>
        void OpenOver(Screen screen)
        {
            ShowOnly(screen);
            screen.Show();
            ui.Lock(0.2f);
        }

        /// <summary>«Назад»: у шинок, якщо герой там, інакше в меню.</summary>
        public void CloseScreen()
        {
            Save.Save();
            if (Tavern != null) ShowTavern();
            else OpenMenu();
        }

        /// <summary>Натиснули на підпис: герой одразу опиняється поруч.</summary>
        public void Visit(Station station)
        {
            if (State != GameState.Tavern || !tavernScreen.Visible) return;
            if (Tavern.Near != station) Tavern.GoTo(station);
            Use(station);
        }

        void Use(Station station)
        {
            Tavern.Face(station);
            switch (station.id)
            {
                case StationId.Door: OpenOver(expedition); break;
                case StationId.Barkeep:
                    if (tavernScreen.Hurry(Tales.Host)) break;
                    audioHub.Play(Sound.Talk, 0.5f);
                    OpenOver(shop);
                    break;
                case StationId.Stove: OpenOver(meals); break;
                case StationId.Board: OpenOver(challenges); break;
                case StationId.Book: audioHub.Play(Sound.Slash, 0.25f, 1.7f); OpenOver(bestiary); break;
                case StationId.Heroes: OpenOver(heroes); break;
                default:
                    if (tavernScreen.Hurry(Tales.Bard)) break;
                    audioHub.Play(Sound.Talk, 0.6f);
                    TalkToKobzar();
                    break;
            }
        }

        /// <summary>Спершу головне, кожне по разу, далі байки по колу.</summary>
        void TalkToKobzar()
        {
            int story = Tales.NextStory(Save);
            if (story < 0)
            {
                tavernScreen.Say((Tales.Bard, Tales.Kobzar[Save.tales++ % Tales.Kobzar.Length]));
                return;
            }
            Save.kobzarStory = story + 1;
            Save.Save();
            tavernScreen.Say(Array.ConvertAll(Tales.KobzarStory[story], text => (Tales.Bard, text)));
        }

        /// <summary>Гості озиваються самі, коли герой поруч, але нікого не перебивають. Кожен — раз за відвідини.</summary>
        void ListenToGuests()
        {
            if (tavernScreen.IsBusy) return;
            if (Tavern.NearVillager >= 0 && TrySpeak(Tales.Villager(Tavern.NearVillager, Save))) return;
            if (Tavern.Near?.id != StationId.Heroes) return;
            // Щоночі першим починає інший.
            for (int i = 0; i < Defs.Heroes.Length; i++)
            {
                var friend = (HeroId)((Save.nights + i) % Defs.Heroes.Length);
                if (friend != SelectedHero && TrySpeak(Tales.Friend(friend, Save))) return;
            }
        }

        bool TrySpeak((string who, string text) line)
        {
            if (!spoke.Add(line.who)) return false;
            audioHub.Play(Sound.Talk, 0.4f);
            tavernScreen.Say(line);
            return true;
        }

        public void ChooseWorld(BiomeId world)
        {
            if (!Save.IsOpen(world)) return;
            Save.startWorld = (int)world;
            expedition.Refresh();
        }

        public void OrderMeal(MealId id)
        {
            if (!Save.TryOrder(id)) return;
            Save.Save();
            audioHub.Play(Sound.Heal);
            meals.Refresh();
        }

        /// <summary>За столом: кличе нового героя або бере з собою вже знайомого.</summary>
        public void PickHero(HeroId id)
        {
            if (!Save.heroes[(int)id])
            {
                if (!Save.TryUnlock(id)) return;
                audioHub.Play(Sound.Evolve);
            }
            bool changed = SelectedHero != id;
            SelectedHero = id;
            Save.hero = (int)id;
            Save.Save();
            heroes.Refresh();
            if (!changed || Tavern == null) return;
            // Герої міняються місцями за столом.
            var station = Tavern.Near;
            Tavern.Destroy();
            Tavern = new Tavern(art, audioHub, id, Save.rescued, Save.finished, transform);
            if (station != null) Tavern.GoTo(station);
        }

        public void OpenSettings()
        {
            bool fromPause = State == GameState.Paused;
            settings.onClose = () =>
            {
                Save.Save();
                if (!fromPause) { OpenMenu(); return; }
                ShowOnly(pause);
                pause.Show(Run);
            };
            ShowOnly(settings);
            settings.Show();
        }

        public void ApplySettings()
        {
            var options = Save.options;
            Options.Active = options;
            AudioListener.volume = options.master;
            audioHub.musicVolume = options.music;
            audioHub.soundVolume = options.sound;
            input.ApplyKeys(options.keys);
            hud.SetScale(HudScale);
            UiKit.ShowFocus = input.Scheme != ControlScheme.Touch;
            fps.gameObject.SetActive(options.showFps);
            GraphicsOptions.Apply(options, volume);
        }

        public void WipeProgress()
        {
            Save = Save.Wiped();
            Save.Save();
            SelectedHero = HeroId.Lamplighter;
            rules = NightRules();
            PrepareRun();
        }

        public void Quit()
        {
            Save.Save();
            Application.Quit();
        }

        // ---------- Герої та крамниця ----------

        public void CycleHero(int step)
        {
            int count = Defs.Heroes.Length;
            SelectedHero = (HeroId)(((int)SelectedHero + step + count) % count);
            if (Save.heroes[(int)SelectedHero]) Save.hero = (int)SelectedHero;
            PrepareRun();
            menu.Refresh();
        }

        public void ChangeDarkness(int step)
        {
            Save.darkness = Mathf.Clamp(Save.darkness + step, 0, Save.darknessOpen);
            expedition.Refresh();
        }

        public void UnlockHero()
        {
            if (!Save.TryUnlock(SelectedHero)) return;
            Save.hero = (int)SelectedHero;
            Save.Save();
            audioHub.Play(Sound.Evolve);
            menu.Refresh();
            menu.Show();
        }

        public void Buy(MetaId id)
        {
            if (!Save.TryBuy(id)) return;
            Save.Save();
            audioHub.Play(Sound.Coin);
            shop.Refresh();
        }

        // ---------- Ніч ----------

        RunRules NightRules() => WithEmbers(RunRules.Night(Save.darkness, (BiomeId)Save.startWorld));

        /// <summary>Ніч пам'ятає, які жарини були вдома на її початку, тому тут копія.</summary>
        RunRules WithEmbers(RunRules next)
        {
            next.embersHome = (bool[])Save.embers.Clone();
            return next;
        }

        void PrepareRun()
        {
            Run?.Destroy();
            int seed = NextSeed ?? UnityEngine.Random.Range(1, int.MaxValue);
            Run = new Run(art, audioHub, cameraRig, SelectedHero, Save.meta, rules, seed, transform);
            Run.Announce = hud.Announce;
            Run.Flash = hud.Flash;
            Run.Rumble = Rumble;
            hud.Reset(Run);
            finishedFor = 0f;
            banked = false;
            OpenedDarkness = false;
            ChallengeReward = 0;
            FoundWorlds = "";
            cameraRig.Snap(Run.hero.Position, State == GameState.Playing ? CameraMode.Game : CameraMode.Menu);
            atmosphere.Snap(Run.world.Biome);
        }

        /// <summary>Звичайна ніч.</summary>
        public void StartRun() => Begin(NightRules());

        public void StartEndless() => Begin(WithEmbers(RunRules.Endless(Save.darkness, (BiomeId)Save.startWorld)));

        public void StartChallenge(ChallengeDef challenge) => Begin(challenge.CreateRules());

        /// <summary>Ще раз те саме.</summary>
        public void Restart()
        {
            if (rules.challenge != null) StartChallenge(rules.challenge);
            else if (rules.IsEndless) StartEndless();
            else StartRun();
        }

        void Begin(RunRules next)
        {
            // Неоплаченим героєм можна милуватися в меню, але не грати.
            if (!Save.heroes[(int)SelectedHero]) SelectedHero = (HeroId)Save.hero;
            rules = next;
            EatMeal();
            bool fromMenu = State == GameState.Menu;
            LeaveTavern();
            // Крамниця могла змінити характеристики, тож ніч завжди готується заново.
            PrepareRun();
            // З меню камера злітає над героєм, з шинку чи після ночі — одразу на місці.
            if (!fromMenu) cameraRig.Snap(Run.hero.Position, CameraMode.Game);
            State = GameState.Playing;
            Time.timeScale = 1f;
            ShowOnly(null);
            hud.SetVisible(true);
            audioHub.PlayMusic(Track.Night, Run.world.Biome);
            if (Save.nights == 0) hud.Announce(input.Scheme == ControlScheme.Touch ? "Ліворуч — рух, праворуч — ривок" : L.F("{0} — рух, {1} — ривок", input.MovePrompt, input.Prompt(KeySlot.Dash)), "Зброя б'є сама. Збирай іскри, щоб сильнішати");
            if (Run.HasChoice) OfferOrAutoPick();
        }

        /// <summary>Замовлена страва діє саме цієї ночі. Виклики чесні для всіх, там її не їдять.</summary>
        void EatMeal()
        {
            if (rules.ignoreHut || Save.meal == (int)MealId.None) return;
            rules.meal = (MealId)Save.meal;
            if (rules.meal == MealId.Varenyky) rules.gifts++;
            Save.meal = (int)MealId.None;
            Save.Save();
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            State = GameState.Paused;
            StopRumble();
            Time.timeScale = 0f;
            pause.Show(Run);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            State = GameState.Playing;
            Time.timeScale = 1f;
            ShowOnly(null);
        }

        public void GiveUp()
        {
            Time.timeScale = 1f;
            Run.Finish(Outcome.Dead);
            ShowResults();
        }

        public void ChooseOffer(int index)
        {
            if (State != GameState.Choosing || index >= offers.Count) return;
            Run.Choose(offers[index]);
            audioHub.Play(Sound.Click);
            ContinueOrOffer();
        }

        public void Reroll()
        {
            if (State != GameState.Choosing || Run.RerollsLeft <= 0) return;
            Run.RerollsLeft--;
            ShowOffers();
        }

        void ContinueOrOffer()
        {
            if (Run.HasChoice) { OfferOrAutoPick(); if (State == GameState.Choosing) return; }
            State = GameState.Playing;
            Time.timeScale = 1f;
            ShowOnly(null);
        }

        public void EnableAutoPick()
        {
            Save.options.autoPick = true;
            Save.Save();
            ContinueOrOffer();
            hud.Announce("Картки обираються самі", "Вимкнути можна в налаштуваннях");
        }

        void OfferOrAutoPick()
        {
            if (!rules.IsEndless || !Save.options.autoPick) { ShowOffers(); return; }
            State = GameState.Playing;
            Time.timeScale = 1f;
            while (Run.HasChoice)
            {
                var cards = Run.MakeOffers();
                var offer = cards[Run.loadout.AutoPick(cards, Run.random)];
                Run.Choose(offer);
                string name = offer.type == OfferType.Passive ? Defs.Passives[offer.id].name : offer.type == OfferType.Weapon || offer.type == OfferType.Evolve ? Run.loadout.NameOf((WeaponId)offer.id) : "";
                if (name != "") Run.fx.Text(Run.hero.Position + Vector3.up, "+ " + name, UiKit.Gold, 0.9f);
            }
        }

        void ShowOffers()
        {
            State = GameState.Choosing;
            Time.timeScale = 0f;
            offers = Run.MakeOffers();
            levelUp.Show(Run, offers, Run.PendingGifts == 0 && Run.PendingChests > 0);
        }

        void ShowResults()
        {
            Bank();
            State = GameState.Results;
            // Без спогадів фінал був би без пояснення: четверту жарину могли здобути цієї ж ночі.
            if (Run.Outcome == Outcome.Won && Run.SunComes && Save.EndingDue) Recall(() => ShowEnding(OpenResults));
            else OpenResults();
        }

        void OpenResults()
        {
            ShowOnly(results);
            hud.SetVisible(true);
            results.Show(Run, bankedRecord);
        }

        /// <summary>Зараховує здобуте рівно один раз за ніч.</summary>
        void Bank()
        {
            if (banked) return;
            banked = true;
            bool won = Run.Outcome == Outcome.Won;
            Save.nights++;
            var found = new List<string>();
            foreach (var world in new HashSet<BiomeId>(Run.visited))
                if (!Save.IsOpen(world)) found.Add(Biomes.Of(world).name);
            FoundWorlds = string.Join(", ", found);
            Save.Remember(Run);
            // Кінець історії: Вія здолано, коли всі жарини були зі мною або вдома.
            Save.finished |= won && Run.SunComes;
            if (rules.challenge != null)
            {
                if (won && !Save.IsDone(rules.challenge))
                {
                    Save.challenges.Add(rules.challenge.id);
                    ChallengeReward = rules.challenge.reward;
                }
                bankedRecord = false;
            }
            else if (rules.IsEndless)
            {
                bankedRecord = Run.Time > Save.endlessTime;
                Save.endlessTime = Mathf.Max(Save.endlessTime, Run.Time);
                Save.endlessKills = Mathf.Max(Save.endlessKills, Run.Kills);
                Save.endlessLevel = Mathf.Max(Save.endlessLevel, Run.Level);
            }
            else
            {
                if (won)
                {
                    Save.wins++;
                    OpenedDarkness = rules.darkness == Save.darknessOpen && Save.darknessOpen < Defs.MaxDarkness;
                    if (OpenedDarkness) Save.darknessOpen++;
                }
                bankedRecord = Run.Time > Save.bestTime;
                Save.bestTime = Mathf.Max(Save.bestTime, Run.Time);
            }
            Save.coins += Run.Coins + ChallengeReward;
            Save.bestKills = Mathf.Max(Save.bestKills, Run.Kills);
            Save.Save();
        }

        // ---------- Крок ----------

        void Update()
        {
            float real = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            input.Tick();
            if (rumbleLeft > 0f && (rumbleLeft -= Time.unscaledDeltaTime) <= 0f) StopRumble();
            if (State != GameState.Playing) UiKit.KeepFocus();
            switch (State)
            {
                case GameState.Menu:
                    if (input.IsRebinding) break;
                    Run.TickIdle(Time.deltaTime);
                    if (settings.Visible)
                    {
                        if (input.TabStep != 0) settings.StepTab(input.TabStep);
                        if (input.Back) settings.onClose();
                    }
                    // «Назад» погоджується з мовою, яка вже стоїть.
                    else if (languages.Visible) { if (input.Back) ChooseLanguage(L.Current.code); }
                    else if (menu.Visible) { if (input.TabStep != 0) CycleHero(input.TabStep); }
                    // У спогадах і фіналі «Назад» гортає сторінку, це робить сам екран.
                    else if (input.Back && !memory.Visible && !ending.Visible) OpenMenu();
                    break;
                case GameState.Tavern:
                    TickTavern();
                    break;
                case GameState.Playing:
                    if (input.Pause || touch.TakePause()) { Pause(); break; }
                    Step(Pilot != null ? Pilot(Run) : new HeroCommand { move = input.Move + touch.Move, dash = (input.Dash | touch.TakeDash()) && Time.frameCount > playingSince + 1 }, Time.deltaTime);
                    break;
                case GameState.Choosing:
                    for (int i = 0; i < 3; i++)
                        if (input.Card(i)) { ChooseOffer(i); break; }
                    if (State == GameState.Choosing && input.Reroll) Reroll();
                    break;
                case GameState.Paused:
                    if (input.IsRebinding) break;
                    if (settings.Visible)
                    {
                        if (input.TabStep != 0) settings.StepTab(input.TabStep);
                        if (input.Back) settings.onClose();
                    }
                    else if (input.Pause || input.Back) Resume();
                    break;
                case GameState.Results:
                    Run.Tick(default, Time.deltaTime);
                    break;
            }
            foreach (var screen in screens)
                if (screen.Visible) screen.Tick(real);
            TickFps();
            hud.SetQuiet(State != GameState.Playing);
            bool walking = State == GameState.Tavern && tavernScreen.Visible;
            touch.SetVisible((State == GameState.Playing || walking) && input.Scheme == ControlScheme.Touch);
            if (Tavern != null) touch.Refresh(Tavern, tavernScreen.Unfinished);
            else touch.Refresh(Run);
            if (State != GameState.Menu && State != GameState.Tavern) hud.Refresh(Run, view, Time.deltaTime);
        }

        /// <summary>Наново розставляє те, що прив'язане до сцени (для знімків іншого розміру).</summary>
        public void RefreshOverlays()
        {
            foreach (var screen in screens)
                if (screen.Visible) screen.Tick(0f);
            if (State != GameState.Menu && State != GameState.Tavern) hud.Refresh(Run, view, 0f);
        }

        void TickTavern()
        {
            if (!tavernScreen.Visible)
            {
                Tavern.Tick(Vector2.zero, Time.deltaTime);
                if (input.Back) CloseScreen();
                return;
            }
            Tavern.Tick(input.Move + touch.Move, Time.deltaTime);
            // Натискання, яким щойно закрили екран, не має відкрити його знову.
            if (Time.frameCount <= tavernSince + 1) return;
            bool use = input.Use | touch.TakeDash();
            if (input.Back || input.Pause || touch.TakePause()) { OpenMenu(); return; }
            if (input.TabStep != 0) Tavern.Step(input.TabStep);
            else if (use && (tavernScreen.Unfinished || Tavern.Near == null)) tavernScreen.Continue();
            else if (use) { Use(Tavern.Near); return; }
            ListenToGuests();
        }

        void TickFps()
        {
            if (!Save.options.showFps) return;
            fpsFrames++;
            fpsTime += Time.unscaledDeltaTime;
            if (fpsTime < 0.5f) return;
            fps.text = L.F("{0:0} к/с", fpsFrames / fpsTime);
            fpsTime = 0f;
            fpsFrames = 0;
        }

        /// <summary>Один крок ночі. Викликається щокадру; тести можуть викликати його напряму.</summary>
        public void Step(HeroCommand command, float dt)
        {
            Run.Tick(command, dt);
            if (Run.Outcome == Outcome.None)
            {
                audioHub.Intensity = Mathf.Clamp01(Run.enemies.Alive.Count / 60f);
                audioHub.PlayMusic(Run.enemies.Boss != null ? Track.Boss : Track.Night, Run.world.Biome);
                if (Run.HasChoice)
                {
                    audioHub.Play(Sound.LevelUp, 0.8f);
                    OfferOrAutoPick();
                }
                return;
            }

            if (finishedFor == 0f)
            {
                Bank();
                bool won = Run.Outcome == Outcome.Won;
                audioHub.PlayMusic(won && Run.SunComes ? Track.Dawn : Track.Menu);
                audioHub.Play(won ? Sound.Win : Sound.Lose);
                if (won && Run.SunComes) hud.Announce("Світанок!", "Нечисть згоріла в перших променях");
                else if (won && rules.goal == Goal.Dawn) hud.Announce("Треті півні!", "Вій пішов під землю. Сіріє, а сонця нема");
                else if (won) hud.Announce("Виклик здолано!", Run.Biome.retreat);
            }
            finishedFor += dt;
            if (finishedFor > (Run.Outcome == Outcome.Won ? 6f : 1.8f)) ShowResults();
        }

        void LateUpdate()
        {
            if (Tavern != null)
            {
                cameraRig.Follow(Tavern.CameraFocus(view.aspect), CameraMode.Tavern, Time.deltaTime);
                atmosphere.Tick(BiomeId.Forest, 0f, Mood.Tavern, 1f, Time.deltaTime);
                return;
            }
            bool inGame = State != GameState.Menu;
            // Фінал — завжди світанок, навіть коли його додивляються з меню.
            var mood = ending.Visible ? Mood.Dawn : inGame ? Run.director.Mood : Mood.Night;
            cameraRig.Follow(Run.hero.Position, inGame ? CameraMode.Game : CameraMode.Menu, Time.deltaTime);
            atmosphere.Tick(Run.world.Biome, inGame ? Run.NightTime / Defs.NightLength : 0f, mood, inGame ? Mathf.Lerp(0.02f, 1f, rules.lantern) : 1f, Time.deltaTime, Run.weather);
            Run.fx.CameraRotation = cameraRig.transform.rotation;
        }
    }
}
