using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

namespace TerritoryIO.Gameplay
{
    /// <summary>
    /// BACK OFFICE: game values you can change for every player WITHOUT a new version of the game.
    ///
    /// The values live in one small text file on the internet (by default BackOffice/settings.json in the
    /// GitHub repository). Every key in it is the name of a GameSettings field, for example
    ///     "lifePrice": 40,
    ///     "crownInterval": 45
    /// When the game starts it downloads the file and puts those values over your GameSettings file.
    /// Keys that are not in the file keep the GameSettings value. Keys that start with "_" are notes
    /// and are ignored. Changes reach players the next time they start a game or a level.
    ///
    /// Downloading the file is also the "are we online?" check (see OnlineGate).
    /// </summary>
    public static class BackOffice
    {
        /// <summary>Where the back office file is downloaded from. Set by GameManager (Back Office Url).</summary>
        public static string Url = DefaultUrl;

        public const string DefaultUrl =
            "https://raw.githubusercontent.com/AmitHelfand/territory-io/main/BackOffice/settings.json";

        /// <summary>Used only when the back office file can't be reached, to tell "no internet" from "file missing".</summary>
        public const string FallbackPingUrl = "https://clients3.google.com/generate_204";

        /// <summary>The last back office text that was read correctly (also kept on the device), or "".</summary>
        public static string Json { get; private set; } = "";

        /// <summary>True once a back office file was downloaded in this session.</summary>
        public static bool Loaded { get; private set; }

        /// <summary>Short description of the last download, for the Console and the offline screen.</summary>
        public static string LastStatus { get; private set; } = "not checked yet";

        private const string CacheKey = "TerritoryIO.BackOffice.v1";
        private const int TimeoutSeconds = 8;

        /// <summary>Puts the back office values over the given settings (normally a copy of your GameSettings file).</summary>
        public static void ApplyTo(GameSettings target)
        {
            if (target == null) return;
            if (string.IsNullOrEmpty(Json)) Json = PlayerPrefs.GetString(CacheKey, "");
            if (string.IsNullOrEmpty(Json)) return;
            try
            {
                JsonUtility.FromJsonOverwrite(Json, target);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io back office: could not apply the values (" + e.Message + ").");
            }
        }

        /// <summary>
        /// Downloads the back office file. Calls done(true) when the device is online (even if the file itself
        /// has a problem, then the last good values are kept) and done(false) when there is no internet.
        /// </summary>
        public static IEnumerator Check(Action<bool> done)
        {
            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                LastStatus = "no network (Wi-Fi and mobile data are off)";
                done(false);
                yield break;
            }

            string url = Url;
            if (string.IsNullOrEmpty(url))
            {
                // No back office: only check the internet.
                yield return Ping(done);
                yield break;
            }

            // The extra "?t=" asks for a fresh copy instead of an old cached one.
            string fresh = url + (url.Contains("?") ? "&" : "?") + "t=" + DateTime.UtcNow.Ticks;
            using (UnityWebRequest req = UnityWebRequest.Get(fresh))
            {
                req.timeout = TimeoutSeconds;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    string text = req.downloadHandler.text;
                    if (Validate(text))
                    {
                        if (text != Json) Debug.Log("Territory.io back office: new values loaded.");
                        Json = text;
                        Loaded = true;
                        PlayerPrefs.SetString(CacheKey, text);
                        PlayerPrefs.Save();
                        LastStatus = "back office loaded";
                    }
                    else LastStatus = "back office file has a mistake, using the last good values";
                    done(true);
                    yield break;
                }

                if (req.result == UnityWebRequest.Result.ProtocolError)
                {
                    // The server answered (for example 404 = file not found), so we ARE online.
                    LastStatus = "back office file not found (" + req.responseCode + "), using the last good values";
                    Debug.LogWarning("Territory.io back office: " + LastStatus + ". URL: " + url);
                    done(true);
                    yield break;
                }
            }

            // Could not reach the back office at all: check whether the internet works.
            yield return Ping(done);
        }

        private static IEnumerator Ping(Action<bool> done)
        {
            using (UnityWebRequest ping = UnityWebRequest.Get(FallbackPingUrl))
            {
                ping.timeout = TimeoutSeconds;
                yield return ping.SendWebRequest();
                bool online = ping.result == UnityWebRequest.Result.Success ||
                              ping.result == UnityWebRequest.Result.ProtocolError;
                if (!online) LastStatus = "no internet";
                else if (!string.IsNullOrEmpty(Url)) LastStatus = "back office unreachable, using the last good values";
                else LastStatus = "online";
                done(online);
            }
        }

        private static readonly Regex KeyRegex = new Regex("\"([A-Za-z_][A-Za-z0-9_]*)\"\\s*:");
        private static HashSet<string> fieldNames;

        /// <summary>Checks that the text is valid JSON and warns about keys that are not GameSettings fields (typos).</summary>
        private static bool Validate(string text)
        {
            GameSettings probe = ScriptableObject.CreateInstance<GameSettings>();
            try
            {
                JsonUtility.FromJsonOverwrite(text, probe);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Territory.io back office: the file is not valid JSON, it was ignored. " +
                                 "Check commas and quotes. (" + e.Message + ")");
                return false;
            }
            finally
            {
                UnityEngine.Object.Destroy(probe);
            }

            if (fieldNames == null)
            {
                fieldNames = new HashSet<string>();
                foreach (FieldInfo f in typeof(GameSettings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    fieldNames.Add(f.Name);
                foreach (string name in LevelTuning.FieldNames) fieldNames.Add(name); // inside "levels"
            }
            foreach (Match m in KeyRegex.Matches(text))
            {
                string key = m.Groups[1].Value;
                if (key.StartsWith("_") || fieldNames.Contains(key)) continue;
                if (key.Length == 1 && "rgba".Contains(key)) continue; // parts of a colour
                Debug.LogWarning("Territory.io back office: \"" + key + "\" is not a GameSettings name, it is ignored. " +
                                 "Check the spelling (capital letters matter).");
            }
            return true;
        }
    }
}
