#if AUTOPLAY
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Likhtarnyk.Autoplay
{
    /// <summary>
    /// Лише для перевірочної збірки (AUTOPLAY): бот грає у справжньому білді без вікна,
    /// робить знімки й міряє час кадру. У звичайну збірку не потрапляє.
    /// </summary>
    public sealed class AutoCapture : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void AutoReport(string name, string data);

        static void Shot(Game game, string name)
        {
            if (Has("nosnap")) { Log("без знімка " + name); return; }
            AutoReport(name + ".jpg", System.Convert.ToBase64String(Snapshot.Render(game, 1280, 720, Has("noaa") ? 1 : 4)));
        }
        /// <summary>Перемикачі з адреси сторінки: ?nosnap&amp;nomeasure...</summary>
        static bool Has(string flag) => Application.absoluteURL.Contains(flag);
        static void Log(string text) { Debug.Log("[Autoplay] " + text); AutoReport("log", text); }
#else
        static bool Has(string flag) => false;
        static void Shot(Game game, string name) => Snapshot.Take(game, Path.Combine(Directory.GetCurrentDirectory(), "shots", name + ".jpg"));
        static void Log(string text) => Debug.Log("[Autoplay] " + text);
#endif

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if !UNITY_WEBGL
            SaveData.FilePath = Path.Combine(Directory.GetCurrentDirectory(), "autoplay-save.json");
            File.Delete(SaveData.FilePath);
#endif
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type == LogType.Exception || type == LogType.Error) Log("ПОМИЛКА " + text + "\n" + stack);
            };
            DontDestroyOnLoad(new GameObject("AutoCapture", typeof(AutoCapture)));
        }

        IEnumerator Start()
        {
            Time.captureDeltaTime = 1f / 60f;
            Log($"{SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName} якість {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            yield return null;
            var game = GameObject.Find("Game").GetComponent<Game>();
            game.ChooseLanguage(L.Current.code);
            for (int i = 0; i < 200; i++) yield return null;
            Shot(game, "1-menu");
            game.Save.options.quality = 2;
            game.ApplySettings();

            game.OpenTavern();
            for (int i = 0; i < 90; i++) yield return null;
            Shot(game, "1-tavern");
            yield return Worlds(game);

            game.NextSeed = 7;
            game.StartRun();
            var run = game.Run;
            var bot = new Bot(3, 0.14f, true) { Travels = false };
            float[] marks = { 60f, 200f, 420f };
            int mark = 0;
            while (run.Outcome == Outcome.None && mark < marks.Length)
            {
                if (game.State == GameState.Choosing) { game.ChooseOffer(bot.Pick(run, game.Offers)); continue; }
                run.hero.Heal(100f);
                if (run.Time < marks[mark] - 2f) { game.Step(bot.Think(run, 1f / 30f), 1f / 30f); continue; }
                game.Pilot = r => bot.Think(r, 1f / 60f);
                yield return null;
                game.Pilot = null;
                if (run.Time < marks[mark]) continue;
                Shot(game, $"{mark + 2}-night");
                yield return Measure(game, bot);
                mark++;
            }

            // Пізня безкінечна ніч: найважчий випадок для швидкодії.
            game.Save.options.autoPick = true;
            game.StartEndless();
            run = game.Run;
            for (int i = 0; run.Time < 1260f && run.Outcome == Outcome.None; i++)
            {
                run.hero.Heal(1000f);
                run.hero.Protect(1f);
                game.Step(bot.Think(run, 1f / 30f), 1f / 30f);
                if (i % 600 == 0) yield return null;
            }
            for (int i = 0; i < 60; i++) { game.Pilot = r => bot.Think(r, 1f / 60f); run.hero.Heal(1000f); yield return null; }
            game.Pilot = null;
            Shot(game, "5-endless");
            yield return Measure(game, bot);

            game.Save.coins = 77;
            game.Save.Save();
            Log("збереження: " + SaveData.Load().coins);
            Log("Готово");
            Application.Quit(0);
        }

        /// <summary>Крізь брами в усі світи: знімок і час кадру в кожному.</summary>
        static IEnumerator Worlds(Game game)
        {
            game.NextSeed = 11;
            game.StartRun();
            var run = game.Run;
            var bot = new Bot(5, 0.14f, true);
            int seen = 0;
            while (run.Outcome == Outcome.None && seen < 5 && run.Time < 470f)
            {
                if (game.State == GameState.Choosing) { game.ChooseOffer(bot.Pick(run, game.Offers)); continue; }
                run.hero.Heal(1000f);
                if (run.Crossings == seen && !run.gate.IsUsable) { game.Step(bot.Think(run, 1f / 30f), 1f / 30f); if (UnityEngine.Random.value < 0.02f) yield return null; continue; }
                game.Pilot = r => bot.Think(r, 1f / 60f);
                yield return null;
                game.Pilot = null;
                if (run.Crossings == seen) continue;
                seen = run.Crossings;
                Shot(game, $"w{seen}-{run.world.Biome}-crossing");
                for (int i = 0; i < 240 && run.Outcome == Outcome.None; i++)
                {
                    if (game.State == GameState.Choosing) game.ChooseOffer(bot.Pick(run, game.Offers));
                    run.hero.Heal(1000f);
                    game.Pilot = r => bot.Think(r, 1f / 60f);
                    yield return null;
                }
                game.Pilot = null;
                Log($"світ {seen}: {run.world.Biome}, {UiKit.Clock(run.Time)}");
                Shot(game, $"w{seen}-{run.world.Biome}");
                yield return Measure(game, bot);
            }
        }

        /// <summary>Крок гри разом із малюванням 1920×1080 і очікуванням відеокарти.</summary>
        static IEnumerator Measure(Game game, Bot bot)
        {
            if (Has("nomeasure"))
            {
                game.Pilot = r => bot.Think(r, 1f / 60f);
                for (int i = 0; i < 300; i++) { if (game.State == GameState.Choosing) game.ChooseOffer(0); yield return null; }
                game.Pilot = null;
                Log($"300 кадрів, {UiKit.Clock(game.Run.Time)}");
                yield break;
            }
            const int frames = 120;
            var camera = game.cameraRig.GetComponent<Camera>();
            var target = new RenderTexture(1920, 1080, 24) { antiAliasing = Has("noaa") ? 1 : 4 };
            var pixel = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            camera.targetTexture = target;
            double step = 0, draw = 0, worst = 0;
            var watch = new Stopwatch();
            for (int i = 0; i < frames; i++)
            {
                if (game.State == GameState.Choosing) game.ChooseOffer(0);
                game.Run.hero.Heal(100f);
                watch.Restart();
                game.Step(bot.Think(game.Run, 1f / 60f), 1f / 60f);
                double a = watch.Elapsed.TotalMilliseconds;
                camera.Render();
                RenderTexture.active = target;
                pixel.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
                RenderTexture.active = null;
                double b = watch.Elapsed.TotalMilliseconds;
                step += a;
                draw += b - a;
                worst = System.Math.Max(worst, b);
                yield return null;
            }
            camera.targetTexture = null;
            Destroy(target);
            Destroy(pixel);
            Log($"{UiKit.Clock(game.Run.Time)}: ворогів {game.Run.enemies.Alive.Count}, крок {step / frames:F2} мс, кадр {draw / frames:F2} мс, найгірший {worst:F1} мс");
        }
    }
}
#endif
