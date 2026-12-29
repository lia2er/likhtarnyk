using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Likhtarnyk
{
    public sealed class Language
    {
        public string code, name, point;
        /// <summary>Скорочення для тисяч, мільйонів і мільярдів.</summary>
        public string[] units;
        public SystemLanguage system;
        /// <summary>Мові потрібні літери, яких немає в основному шрифті.</summary>
        public bool extended;
    }

    /// <summary>
    /// Переклади. Ключем є український текст, тож код лишається читабельним,
    /// а рядок без перекладу просто показується українською.
    /// Таблиця: Assets/Game/Localization/strings.txt, стовпці розділено табуляцією.
    /// </summary>
    public static class L
    {
        public static readonly Language[] All =
        {
            New("uk", "Українська", SystemLanguage.Ukrainian, ",", "к", "м", "г"),
            New("en", "English", SystemLanguage.English, ".", "K", "M", "B"),
            New("pl", "Polski", SystemLanguage.Polish, ",", "k", "M", "G", true),
            New("de", "Deutsch", SystemLanguage.German, ",", "k", "M", "G"),
            New("fr", "Français", SystemLanguage.French, ",", "k", "M", "G"),
            New("es", "Español", SystemLanguage.Spanish, ",", "k", "M", "G"),
            New("it", "Italiano", SystemLanguage.Italian, ",", "k", "M", "G")
        };

        static readonly Dictionary<string, string[]> table = new Dictionary<string, string[]>();
        static int column;
        static NumberFormatInfo numbers = NumbersFor(All[0]);

        public static Language Current => All[column];
        public static IEnumerable<string> Keys => table.Keys;

        /// <summary>Читає таблицю. Перший рядок — коди мов, перший стовпець — українська.</summary>
        public static void Load(string text)
        {
            table.Clear();
            var lines = text.Replace("\r", "").Split('\n');
            var header = lines[0].Split('\t');
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Length == 0 || lines[i][0] == '#') continue;
                var cells = lines[i].Split('\t');
                var row = new string[All.Length];
                for (int c = 0; c < cells.Length && c < header.Length; c++)
                {
                    int index = IndexOf(header[c]);
                    if (index >= 0) row[index] = cells[c].Replace("\\n", "\n");
                }
                table[row[0]] = row;
            }
        }

        /// <summary>Порожній код — мова системи, а якщо її немає в списку — англійська.</summary>
        public static void Use(string code)
        {
            int index = IndexOf(string.IsNullOrEmpty(code) ? SystemCode() : code);
            column = index < 0 ? 0 : index;
            numbers = NumbersFor(Current);
        }

        public static string SystemCode()
        {
            foreach (var language in All)
                if (language.system == Application.systemLanguage) return language.code;
            return "en";
        }

        public static int IndexOf(string code) => Array.FindIndex(All, language => language.code == code);

        public static string T(string key) => In(column, key);

        /// <summary>Переклад конкретною мовою (індекс у All), навіть якщо обрано іншу.</summary>
        public static string In(int language, string key)
        {
            if (language == 0 || string.IsNullOrEmpty(key) || !table.TryGetValue(key, out var row)) return key;
            return string.IsNullOrEmpty(row[language]) ? key : row[language];
        }

        /// <summary>Переклад шаблону з підставленими значеннями.</summary>
        public static string F(string key, params object[] values) => string.Format(numbers, T(key), values);

        public static string Number(float value, string format) => value.ToString(format, numbers);

        static NumberFormatInfo NumbersFor(Language language)
        {
            var info = (NumberFormatInfo)CultureInfo.InvariantCulture.NumberFormat.Clone();
            info.NumberDecimalSeparator = language.point;
            return info;
        }

        static Language New(string code, string name, SystemLanguage system, string point, string k, string m, string g, bool extended = false) =>
            new Language { code = code, name = name, system = system, point = point, units = new[] { k, m, g }, extended = extended };
    }
}
