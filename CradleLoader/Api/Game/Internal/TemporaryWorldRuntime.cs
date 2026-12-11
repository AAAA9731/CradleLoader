using System;
using nel;
using nel.title;
using UnityEngine;

namespace CradleLoader.API
{
    internal static class TemporaryWorldRuntime
    {
        static SceneTitleTemp startingTitle;
        static string firstMap;
        static bool started;
        static bool returnRequested;
        static bool initializingGame;
        static int readySince = -1;

        internal static bool IsActive => started || !ReferenceEquals(startingTitle, null);

        internal static bool TryStart(string mapKey)
        {
            if (mapKey != null && string.IsNullOrWhiteSpace(mapKey))
                throw new ArgumentException("Map key cannot be blank.", nameof(mapKey));

            SceneTitleTemp title = CLAPI.MainMenu.Current;
            if (IsActive || GameSessionRuntime.IsWorldActive || title == null ||
                (title.state >= 0 && title.state < SceneTitleTemp.STATE.TOP) ||
                title.state == SceneTitleTemp.STATE.QUIT || title.state == SceneTitleTemp.STATE.START_GAME)
                return false;

            startingTitle = title;
            firstMap = mapKey;
            try
            {
                if (title.MdLogo == null) title.initTitleLogo();
                COOK.clear();
                if (CLAPI.MainMenu.StartGame()) return true;
            }
            catch
            {
                End();
                throw;
            }

            if (title.state == SceneTitleTemp.STATE.START_GAME)
            {
                // Vanilla set the state before throwing. Treat it as a temporary world until the transition resolves.
                returnRequested = true;
                return true;
            }
            End();
            return false;
        }

        internal static void TitleFrame(SceneTitleTemp title)
        {
            if (IsActive && (!ReferenceEquals(title, startingTitle) || title.state != SceneTitleTemp.STATE.START_GAME))
                End();
        }

        internal static void BeginGameInitialization() => initializingGame = IsActive && !started;

        internal static void EndGameInitialization() => initializingGame = false;

        internal static void ApplyFirstMap(NelM2DBase game)
        {
            if (!initializingGame || game == null || firstMap == null) return;
            if (game.getMapObject()?.Get(firstMap) != null)
            {
                COOK.first_map_key = firstMap;
                return;
            }

            CLAPI.Errors.Report(new ArgumentException($"No such map: {firstMap}"), "starting a temporary world");
            firstMap = null;
            returnRequested = true;
        }

        internal static void WorldStarted(bool fromSave)
        {
            if (!IsActive) return;
            // Only this request's new game can become temporary.
            if (fromSave) End();
            else started = true;
        }

        internal static bool RequestReturn()
        {
            if (!IsActive) return false;
            returnRequested = true;
            return true;
        }

        internal static void Pump(NelM2DBase game, bool mapReady)
        {
            if (!started) return;
            if (!mapReady)
            {
                readySince = -1;
                return;
            }
            if (readySince < 0) readySince = Time.frameCount;
            // The scene has more initialization to finish immediately after the player is placed.
            if (!returnRequested || Time.frameCount - readySince < 30) return;

            returnRequested = false;
            game.quitGame("SceneTitle");
        }

        internal static void End()
        {
            startingTitle = null;
            firstMap = null;
            started = false;
            returnRequested = false;
            initializingGame = false;
            readySince = -1;
        }
    }
}
