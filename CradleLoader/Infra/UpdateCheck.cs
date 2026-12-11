using System;
using System.Collections.Generic;
using CradleLoader.Localization;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace CradleLoader.Infra
{
    /// <summary>
    /// Startup check for a newer CradleLoader release: downloads the small version manifest from <see cref="CLMeta.UpdateManifestUrl"/> and compares it with the running version.
    /// Only reads the manifest; nothing is downloaded or installed. The result drives the title-screen notice (<see cref="Title.CLUpdateNotice"/>).
    /// Offline or a failed request is only logged, never reported as an error.
    /// </summary>
    internal static class UpdateCheck
    {
        /// <summary>Version of the running CradleLoader.</summary>
        internal static string Current => MyPluginInfo.PLUGIN_VERSION;

        /// <summary>Latest version reported by the manifest; null until the check has succeeded.</summary>
        internal static string Latest { get; private set; }

        /// <summary>Page to open from the notice; the manifest may replace it with an https address.</summary>
        internal static string PageUrl { get; private set; } = CLMeta.DownloadPageUrl;

        /// <summary>True when the manifest reports a version newer than <see cref="Current"/>.</summary>
        internal static bool Available { get; private set; }

        /// <summary>Release notes by manifest key: "en", "zh", "zhTc", "ja".</summary>
        static readonly Dictionary<string, string> notesByKey = new();

        /// <summary>
        /// Release notes for <paramref name="locale"/> (game locale code; null means the current game language).
        /// zh-cn maps to zh, zh-tc to zhTc, en to en, and any other language to ja; falls back to en. Null when there are no notes.
        /// </summary>
        internal static string Notes(string locale)
        {
            locale ??= Locales.Current;
            string lower = locale?.ToLowerInvariant();
            string key = lower switch
            {
                "zh-cn" => "zh",
                "zh-tc" => "zhTc",
                "en" => "en",
                _ => "ja",
            };

            if (notesByKey.TryGetValue(key, out string text) && !string.IsNullOrEmpty(text))
            {
                return text;
            }

            return notesByKey.TryGetValue("en", out text) && !string.IsNullOrEmpty(text) ? text : null;
        }

        /// <summary>Coroutine started once at startup; does nothing when the setting is off.</summary>
        internal static System.Collections.IEnumerator Run()
        {
            if (!Settings.CLSettings.CheckForUpdates)
            {
                Plugin.Logger.LogInfo("[CradleLoader] Update check is off.");
                yield break;
            }

            using var req = UnityWebRequest.Get(CLMeta.UpdateManifestUrl);
            req.timeout = 10;
            yield return req.SendWebRequest();

            // Offline is normal, so this is logged only and never raised as an error notice.
            if (req.result != UnityWebRequest.Result.Success)
            {
                Plugin.Logger.LogInfo($"[CradleLoader] Update check failed: {req.error}");
                yield break;
            }

            try
            {
                JObject root = JObject.Parse(req.downloadHandler.text);
                string remote = (string)root["version"];
                if (string.IsNullOrEmpty(remote))
                {
                    Plugin.Logger.LogWarning("[CradleLoader] Update check: the manifest has no version.");
                    yield break;
                }

                if (!TryParseVersion(remote, out _))
                {
                    Plugin.Logger.LogWarning($"[CradleLoader] Update check: unreadable version \"{remote}\" in the manifest.");
                    yield break;
                }

                if (!IsNewer(remote, Current))
                {
                    Plugin.Logger.LogInfo($"[CradleLoader] Up to date ({Current}; latest {remote}).");
                    yield break;
                }

                string page = (string)root["page"];
                if (page != null && page.StartsWith("https://", StringComparison.Ordinal))
                {
                    PageUrl = page;
                }

                notesByKey.Clear();
                if (root["notes"] is JObject notes)
                {
                    foreach (string key in new[] { "en", "zh", "zhTc", "ja" })
                    {
                        string text = (string)notes[key];
                        if (!string.IsNullOrEmpty(text))
                        {
                            notesByKey[key] = text;
                        }
                    }
                }

                Latest = remote;
                Available = true;
                Plugin.Logger.LogMessage($"[CradleLoader] A newer version is available: {Latest} (running {Current}).");
            }
            catch (Exception e)
            {
                Plugin.Logger.LogWarning($"[CradleLoader] Update check: could not read the manifest: {e.Message}");
            }
        }

        /// <summary>True when <paramref name="remote"/> is a newer version than <paramref name="local"/>; false when either fails to parse.</summary>
        internal static bool IsNewer(string remote, string local)
        {
            return TryParseVersion(remote, out Version r) && TryParseVersion(local, out Version l) && r > l;
        }

        /// <summary>Parses a version, ignoring any pre-release or build suffix after '-' or '+'.</summary>
        static bool TryParseVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            int cut = text.IndexOfAny(new[] { '-', '+' });
            if (cut >= 0)
            {
                text = text.Substring(0, cut);
            }

            return Version.TryParse(text.Trim(), out version);
        }
    }
}
