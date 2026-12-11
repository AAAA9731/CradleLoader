using System;
using evt;
using m2d;
using nel;
using nel.gm;
using UnityEngine;
using CradleLoader.API;
using CradleLoader.EscMenu;
using XX;

namespace CradleLoader
{
    /// <summary>Main entry point of CradleLoader's public API: each module's features come from its static members, such as <see cref="Game"/> and <see cref="Errors"/>.</summary>
    public static partial class CLAPI
    {
        /// <summary>
        /// Entry point of the game capability layer. Mods get the vanilla objects themselves (<c>PR</c>, <c>NelEnemy</c>, <c>Map2d</c>, <c>ItemStorage</c>, <c>NelItem</c>...),
        /// and anything the game does in one line is called on the game directly; this only provides two things: "what happened" events the game lacks (<see cref="Callbacks"/>),
        /// and a few static operations that are awkward or full of pitfalls in vanilla.
        /// </summary>
        /// <remarks>
        /// Common conventions: when something cannot be done (world not built yet, the game refuses) <c>false</c>/<c>null</c> is returned; bad arguments throw <see cref="ArgumentException"/>;
        /// exceptions thrown by the game propagate to the caller as is. Declared <c>partial</c>: the static entries for Enhancer, Skill, Progress and Save/Stores each live in their own file.
        /// </remarks>
        public static partial class Game
        {
            /// <summary>Read-only queries of player input. Queried by game action (not virtual key code), following the player's key rebinding; works for keyboard/mouse and gamepad alike.</summary>
            public static class Input
            {
                /// <summary>Whether the given input action is currently held.</summary>
                public static bool IsHeld(GameInputAction action) => InputBinding.Value(action) > 0f;

                /// <summary>Whether the given input action was just pressed this frame or within the buffer frames; <paramref name="bufferFrames"/> is the input buffer window, 1 means strictly the press edge.</summary>
                public static bool WasPressed(GameInputAction action, int bufferFrames = 1)
                {
                    float v = InputBinding.Value(action);
                    int window = bufferFrames < 1 ? 1 : bufferFrames;
                    return v > 0f && v <= window;
                }

                /// <summary>Whether the given input action was just released this frame; <paramref name="heldFrames"/> requires a minimum hold duration (to tell a tap from a long press), 0 means no limit.</summary>
                public static bool WasReleased(GameInputAction action, int heldFrames = 0)
                {
                    // On the release frame the value is the negative hold frame count (-1 for direction keys), and 0 the next frame; -1024 means this release was swallowed by the game.
                    float v = InputBinding.Value(action);
                    if (v >= 0f || v <= -1024f)
                    {
                        return false;
                    }

                    return heldFrames <= 0 || InputBinding.LastHeldFrames(action) >= heldFrames;
                }

                /// <summary>Gets the vector combined from current direction input, X/Y each -1/0/1 (Y positive downward, matching game coordinates).</summary>
                public static Vector2 Direction
                {
                    get
                    {
                        float x = (IsHeld(GameInputAction.Right) ? 1f : 0f) - (IsHeld(GameInputAction.Left) ? 1f : 0f);
                        float y = (IsHeld(GameInputAction.Down) ? 1f : 0f) - (IsHeld(GameInputAction.Up) ? 1f : 0f);
                        return new Vector2(x, y);
                    }
                }

                /// <summary>Clears the current state of the given key (the game's <c>IN.clearKeyState</c>); when <paramref name="onlyPressDown"/> is true only the "just pressed" edge is cleared and the held state is kept.</summary>
                /// <exception cref="ArgumentException"><paramref name="key"/> is empty.</exception>
                public static void ClearState(string key, bool onlyPressDown = true)
                {
                    if (string.IsNullOrEmpty(key))
                    {
                        throw new ArgumentException("Key cannot be empty.", nameof(key));
                    }

                    IN.clearKeyState(key, onlyPressDown);
                }
            }

            /// <summary>Loading progress of game assets.</summary>
            public static class Assets
            {
                /// <summary>Whether game assets (icons, shaders, fonts, audio sheets) are all loaded; touching <c>MTRX.OMI</c> and the like before that throws NullReferenceException.</summary>
                public static bool IsReady => GameSessionRuntime.IsReady;

                /// <summary>
                /// Runs <paramref name="action"/> once assets are ready: immediately when already ready and earlier queued callbacks have all run; otherwise it is queued and, once ready, run in registration order during CradleLoader's next per-frame dispatch,
                /// not inside the vanilla loading call stack. While the batch queued at readiness has not finished, newly registered ones queue behind it (e.g. calling <c>WhenReady</c> again inside a queued callback). Exceptions thrown by queued callbacks go to the error log.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="action"/> is <c>null</c>.</exception>
                public static void WhenReady(Action action)
                    => GameSessionRuntime.WhenReady(action ?? throw new ArgumentNullException(nameof(action)));
            }

            /// <summary>Game language.</summary>
            public static class Localization
            {
                /// <summary>Gets the locale code the game currently uses (such as <c>"_"</c>/<c>"en"</c>/<c>"zh-cn"</c>); <c>null</c> before the language table is loaded.</summary>
                public static string CurrentLocale => TX.getCurrentFamily()?.key;
            }

            /// <summary>World state: current map and player, map changes, day/night, weather, danger level, dark areas.</summary>
            public static class World
            {
                /// <summary>Whether a temporary new game was accepted and is loading or running.</summary>
                public static bool IsTemporary => TemporaryWorldRuntime.IsActive;

                /// <summary>Starts a new game from the title screen with save writes through the game menus and autosave disabled. Null uses the default first map. An unknown map is reported when the world loads and triggers a return to the title.</summary>
                public static bool TryStartTemporary(string firstMapKey = null) => TemporaryWorldRuntime.TryStart(firstMapKey);

                /// <summary>Requests a return to the title from a temporary game. If loading, the request waits until the player is safely in the map. Returns false when there is no temporary game.</summary>
                public static bool ReturnFromTemporary() => TemporaryWorldRuntime.RequestReturn();

                /// <summary>The current map; <c>null</c> when no map is loaded (title screen, while loading a save, in the gap of a map change).</summary>
                public static Map2d CurrentMap => GameBinding.CurrentMap;

                /// <summary>The player character on the current map; <c>null</c> when absent. The player object is the same across maps.</summary>
                public static PR CurrentPlayer => GameBinding.Player;

                /// <summary>
                /// Switches directly to the given map and returns the new map, bypassing the vanilla transition flow (no fade, transition events and save timing are not handled); returns <c>null</c> before entering the game world.
                /// </summary>
                /// <remarks>
                /// <c>M2DBase.changeMap</c> only moves the player to the new map without changing coordinates. Like the vanilla transition when no warp point is found, this calls <c>setToDefaultPosition</c>,
                /// placing the player at the new map's <c>start</c> label point (or the map center if none); otherwise the player would stay at the old coordinates and might end up out of bounds or inside a wall.
                /// </remarks>
                /// <exception cref="ArgumentException"><paramref name="mapKey"/> is empty, or this version has no such map.</exception>
                public static Map2d ChangeMap(string mapKey)
                {
                    if (string.IsNullOrEmpty(mapKey))
                    {
                        throw new ArgumentException("Map key cannot be empty.", nameof(mapKey));
                    }

                    M2DBase m2d = M2DBase.Instance;
                    if (m2d == null)
                    {
                        return null;
                    }

                    Map2d target = FindMap(m2d, mapKey)
                        ?? throw new ArgumentException($"No such map in this game version: {mapKey}.", nameof(mapKey));
                    Map2d changed = m2d.changeMap(target) ?? target;
                    GameBinding.Player?.setToDefaultPosition(no_set_camera: false, changed);
                    return changed;
                }

                /// <summary>Whether this version has the map, without switching or any side effects; <c>false</c> before entering the game world.</summary>
                public static bool HasMap(string mapKey)
                {
                    M2DBase m2d = M2DBase.Instance;
                    return !string.IsNullOrEmpty(mapKey) && m2d != null && FindMap(m2d, mapKey) != null;
                }

                static Map2d FindMap(M2DBase m2d, string mapKey) => m2d.getMapObject()?.Get(mapKey);

                /// <summary>Whether it is currently night; <c>false</c> before the day/night controller is built.</summary>
                public static bool IsNight => GameBinding.Night?.isNight() ?? false;

                /// <summary>Whether the given weather is currently active (several can be active at once); <c>false</c> before the day/night controller is built.</summary>
                public static bool HasWeather(GameWeather weather)
                    => GameBinding.Night?.hasWeather((WeatherItem.WEATHER)(uint)weather) ?? false;

                /// <summary>Whether the two weather kinds conflict according to either of the game's weather definitions.</summary>
                public static bool WeatherConflicts(GameWeather first, GameWeather second) =>
                    WeatherOverrideRuntime.Conflicts(first, second);

                /// <summary>Overrides weather until disposed or the world ends. Empty is clear weather. Later conflicting entries win. The most recent live override wins. Returns null outside a world.</summary>
                public static IDisposable OverrideWeather(params GameWeather[] weather) =>
                    WeatherOverrideRuntime.Begin(weather);

                /// <summary>
                /// Forces the given weather and returns whether it took effect; uses the game's "temporary weather" channel, because writing the base weather directly is wiped at the next day/night advance.
                /// <see cref="GameWeather.Normal"/> is treated as "clear weather". Returns <c>false</c> before the day/night controller is built or during a scoped <see cref="OverrideWeather"/>.
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="weather"/> is not a value defined by the enum.</exception>
                public static bool SetWeather(GameWeather weather)
                {
                    if (!Enum.IsDefined(typeof(GameWeather), weather))
                    {
                        throw new ArgumentException($"Unknown weather: {weather}.", nameof(weather));
                    }

                    NightController night = GameBinding.Night;
                    if (night == null || WeatherOverrideRuntime.IsActive(night))
                    {
                        return false;
                    }

                    if (weather == GameWeather.Normal)
                    {
                        night.initTemporaryWeather(TemporaryWeatherFlagKey, -1);
                        night.clearWeather();
                        return true;
                    }

                    // Bit mask follows the same convention as WeatherChangedEventArgs.Has; read back after writing to confirm.
                    night.initTemporaryWeather(TemporaryWeatherFlagKey, 1 << (int)weather);
                    return HasWeather(weather);
                }

                /// <summary>Clears current weather effects, including weather forced by <see cref="SetWeather"/> (same as <c>SetWeather(GameWeather.Normal)</c>); <c>false</c> before the controller is built or during a scoped override.</summary>
                public static bool ClearWeather() => SetWeather(GameWeather.Normal);

                /// <summary>Gets the current danger level: the 0–10 float scale used for enemy strength, not the danger count shown on the player status page; 0 before the controller is built.</summary>
                public static float DangerLevel => GameBinding.Night?.getDangerLevel() ?? 0f;

                /// <summary>Sets the manually added danger (0–45, clamped by the game); base danger cannot be safely rewritten from outside. Returns <c>false</c> before the controller is built.</summary>
                /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is negative.</exception>
                public static bool SetDangerBonus(int value)
                {
                    if (value < 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(value), value, "Danger bonus cannot be negative.");
                    }

                    NightController night = GameBinding.Night;
                    night?.setAdditionalDangerLevelManual(value);
                    return night != null;
                }

                /// <summary>
                /// Turns the current map's dark areas on or off (the effect of the vanilla event commands <c>DARK_ACTIVATE</c>/<c>DARK_DEACTIVATE</c>); returns <c>false</c> before entering the game world.
                /// From 0.30 dark areas have a 0–1 intensity; this writes 1/0, the same as the vanilla commands.
                /// </summary>
                public static bool SetDark(bool enabled)
                {
                    M2DBase m2d = M2DBase.Instance;
                    if (m2d == null)
                    {
                        return false;
                    }

#if AIC_030_OR_GREATER
                    m2d.map_dark_area_level = enabled ? 1f : 0f;
#else
                    m2d.map_dark_area = enabled;
#endif
                    return true;
                }

                /// <summary>Flag key CradleLoader uses when setting temporary weather, so it and the game's own temporary weather do not override each other.</summary>
                const string TemporaryWeatherFlagKey = "cl_weather";
            }

            /// <summary>Query entry for item definitions.</summary>
            public static class Items
            {
                /// <summary>Gets an item definition by vanilla item key or by a mod's item, plugin or skill id; <c>null</c> when not found or the item table is not built yet (nothing is written to the game log).</summary>
                public static NelItem Find(string itemKey)
                {
                    if (string.IsNullOrEmpty(itemKey) || NelItem.OData == null)
                    {
                        return null;
                    }

                    return NelItem.GetById(itemKey, no_error: true)
                        ?? NelItem.GetById(Addons.Adapters.AliceItemCatalogAdapter.NativeKeyOfAddonId(Addons.AddonRuntime.Catalog, itemKey), no_error: true);
                }
            }

            /// <summary>Item storage containers. Other containers (valuables, enhancers, home warehouse) are taken directly from the game's <c>NelM2DBase.IMNG</c>.</summary>
            public static class Inventory
            {
                /// <summary>The main inventory; <c>null</c> when the item manager is not built yet (title screen, while loading a save).</summary>
                public static ItemStorage Main => GameBinding.Inventory;
            }

            /// <summary>
            /// The in-game ESC menu: open requests and CradleLoader custom categories. The menu object itself is the game's <c>UiGameMenu</c>; other queries read it directly.
            /// </summary>
            public static class Menu
            {
                /// <summary>Whether the menu is actually active right now; reports only the real state, so a pending open request does not count as open.</summary>
                public static bool IsOpen => GameBinding.Menu?.isActive() ?? false;

                /// <summary>The currently active game menu; <c>null</c> when not active (including while an open request is still queued).</summary>
                public static UiGameMenu Current
                {
                    get
                    {
                        UiGameMenu menu = GameBinding.Menu;
                        return menu != null && menu.isActive() ? menu : null;
                    }
                }

                /// <summary>
                /// Requests opening the game menu through the normal vanilla <c>menu_open</c> request flow (not calling <c>UiGameMenu.activate()</c> directly);
                /// the actual opening is signaled by <see cref="Callbacks.GameMenuOpened"/>. Returns <c>true</c> when the request is accepted (including when already open or a request is already queued);
                /// returns <c>false</c> when the world is not ready or the current state does not allow opening the menu.
                /// </summary>
                public static bool Open()
                {
                    NelM2DBase m2d = GameBinding.NelM2D;
                    if (m2d == null || m2d.GM == null || m2d.curMap == null || m2d.PlayerNoel == null)
                    {
                        return false;
                    }

                    if (m2d.GM.isActive() || m2d.menu_open_ == NelM2DBase.MENU_OPEN.OPEN)
                    {
                        return true;
                    }

                    if (!m2d.can_open_gamemenu || !m2d.pre_map_active || m2d.transferring_game_stopping || m2d.Freezer.isPausing())
                    {
                        return false;
                    }

                    m2d.menu_open = NelM2DBase.MENU_OPEN.OPEN;
                    return m2d.menu_open_ == NelM2DBase.MENU_OPEN.OPEN;
                }

                /// <summary>Appends a custom category to the left of the game menu, with content filled by <paramref name="buildContent"/> through the Designer API.</summary>
                /// <param name="displayName">Text shown on the left category button; <c>&amp;&amp;key</c> is evaluated in the current language and follows language changes</param>
                /// <param name="buildContent">How to fill the content area when the category opens</param>
                /// <param name="canEnter">Whether the category can be entered; returning false shows the vanilla "locked" effect</param>
                /// <param name="insertIndex">Insert position (0 is the first after the vanilla categories); -1 appends at the end</param>
                /// <returns>The assigned <c>CATEG</c> integer value (custom categories start at 12 and keep their value after registration)</returns>
                /// <exception cref="ArgumentNullException"><paramref name="buildContent"/> is <c>null</c>.</exception>
                /// <exception cref="ArgumentException">The insert position is invalid.</exception>
                public static int AddCategory(
                    string displayName, Action<UiBoxDesigner> buildContent, Func<bool> canEnter = null, int insertIndex = -1)
                    => GameMenuCategories.Add(displayName, buildContent, canEnter, insertIndex);
            }

            /// <summary>Story events. The running event is <c>EV.curEv</c>; other state (content tables, skip settings...) is on the game's static class <c>EV</c>.</summary>
            public static class Events
            {
                /// <summary>
                /// Queues the given event at the end of the event stack and returns the game's event reader; when no event is running it starts right away (and may already be finished before returning).
                /// Actually starting is signaled by <see cref="Callbacks.EventOpened"/>.
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="eventKey"/> is empty.</exception>
                public static EvReader Start(string eventKey)
                {
                    if (string.IsNullOrEmpty(eventKey))
                    {
                        throw new ArgumentException("Event key cannot be empty.", nameof(eventKey));
                    }

                    return EV.stack(eventKey, 0, -1, null, null);
                }

                /// <summary>
                /// Inserts the given event at the front of the event stack and ends the current event so it runs next; returns its event reader.
                /// Returns <c>null</c> when the current event refuses to close (the new event stays on top of the stack and runs after the current one ends).
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="eventKey"/> is empty.</exception>
                public static EvReader Change(string eventKey)
                {
                    if (string.IsNullOrEmpty(eventKey))
                    {
                        throw new ArgumentException("Event key cannot be empty.", nameof(eventKey));
                    }

                    bool hadActiveEvent = EV.isActive(true);
                    EvReader reader = EV.stack(eventKey, 0, 0, null, null);
                    if (hadActiveEvent)
                    {
                        if (!EV.evEnd(false))
                        {
                            return null;
                        }

                        EV.evStart();
                    }

                    return reader;
                }
            }

            /// <summary>Quests. A quest definition is <c>QuestTracker.Quest</c>; a row in the tracking list is <c>QuestTracker.QuestProgress</c>.</summary>
            public static class Quests
            {
                /// <summary>The quest tracker; <c>null</c> before the world is built.</summary>
                public static QuestTracker Tracker => GameBinding.Quests;

                /// <summary>Gets a vanilla quest definition by quest key name; <c>null</c> when this version has no such quest or the quest system is not built yet (nothing is written to the game log).</summary>
                public static QuestTracker.Quest Find(string questKey)
                    => string.IsNullOrEmpty(questKey) ? null : GameBinding.Quests?.Get(questKey, no_error: true);

                /// <summary>
                /// Gets the quest's current progress row; <c>null</c> when it is not in the active list (and, when <paramref name="includeFinished"/> is true, not in the finished list either).
                /// Whether it is finished uses the game's <c>Progress.finished</c>.
                /// </summary>
                public static QuestTracker.QuestProgress GetProgress(string questKey, bool includeFinished = true)
                {
                    QuestTracker tracker = GameBinding.Quests;
                    QuestTracker.Quest quest = Find(questKey);
                    return tracker == null || quest == null ? null : tracker.getProgressObject(quest, includeFinished);
                }
                /// <summary>
                /// Removes a quest with the same semantics as the game's <c>QuestTracker.remove</c>: always removes from the active list, and also from the finished list when <paramref name="alsoFinished"/> is true.
                /// Returns whether anything was actually removed (removal triggers <see cref="Callbacks.QuestRemoved"/>); <c>false</c> when this version has no such quest or the quest system is not built yet.
                /// </summary>
                /// <exception cref="ArgumentException"><paramref name="questKey"/> is empty.</exception>
                public static bool Remove(string questKey, bool alsoFinished = false)
                {
                    if (string.IsNullOrEmpty(questKey))
                    {
                        throw new ArgumentException("Quest key cannot be empty.", nameof(questKey));
                    }

                    QuestTracker tracker = GameBinding.Quests;
                    QuestTracker.Quest quest = Find(questKey);
                    if (tracker == null || quest == null)
                    {
                        return false;
                    }

                    bool present = tracker.getProgressObject(quest, false) != null
                                   || (alsoFinished && tracker.getProgressObject(quest, true) != null);
                    if (!present)
                    {
                        return false;
                    }

                    tracker.remove(questKey, alsoFinished);
                    return true;
                }
            }

            /// <summary>Money. Add with <see cref="Add"/>; spend with <see cref="Spend"/>, which does not deduct and returns <c>false</c> when the balance is insufficient.</summary>
            public static class Economy
            {
                /// <summary>Gets the game's maximum holding for a single currency.</summary>
                public static uint MaxAmount => CoinStorage.MAX_COUNT;

                /// <summary>Gets the current holding of the given currency.</summary>
                /// <exception cref="ArgumentException"><paramref name="currency"/> is not a value defined by the enum.</exception>
                public static uint GetAmount(GameCurrency currency) => CoinStorage.getCount(ToNative(currency));

                /// <summary>Adds to the given currency and returns the balance after the change (anything above the cap is clamped by the game).</summary>
                /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is negative.</exception>
                /// <exception cref="ArgumentException"><paramref name="currency"/> is not a value defined by the enum.</exception>
                public static uint Add(GameCurrency currency, int amount)
                {
                    CoinStorage.CTYPE type = ToNative(currency);
                    if (amount < 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use Spend to reduce money.");
                    }

                    if (amount > 0)
                    {
                        CoinStorage.addCount(amount, type);
                    }

                    return CoinStorage.getCount(type);
                }

                /// <summary>Deducts the given currency and returns whether it succeeded; does not deduct and returns <c>false</c> when the balance is insufficient.</summary>
                /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is negative.</exception>
                /// <exception cref="ArgumentException"><paramref name="currency"/> is not a value defined by the enum.</exception>
                public static bool Spend(GameCurrency currency, int amount)
                {
                    CoinStorage.CTYPE type = ToNative(currency);
                    if (amount < 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(amount), amount, "Use Add to increase money.");
                    }

                    if (CoinStorage.getCount(type) < (uint)amount)
                    {
                        return false;
                    }

                    if (amount > 0)
                    {
                        CoinStorage.reduceCount(amount, type);
                    }

                    return true;
                }

                static CoinStorage.CTYPE ToNative(GameCurrency currency)
                {
                    if (!Enum.IsDefined(typeof(GameCurrency), currency))
                    {
                        throw new ArgumentException($"Unknown currency: {currency}.", nameof(currency));
                    }

                    return (CoinStorage.CTYPE)(int)currency;
                }
            }

            /// <summary>Sound effects and background music. Volumes are read and written directly through the game's static properties such as <c>SND.volume</c>.</summary>
            public static class Audio
            {
                /// <summary>
                /// Plays the given sound with a newly created vanilla player and returns it; <c>null</c> when the limit of sounds playing at once is reached or the game failed to start playback.
                /// When <paramref name="loop"/> is true, the player is replayed automatically whenever it stops (a looping sound never finishes on its own; it was most likely preempted by CRI for its voice), until stopped with <see cref="Stop"/> or the world unloads;
                /// calling the player's own stop method is treated as an unexpected stop and replayed, so use <see cref="Stop"/> to stop it.
                /// Non-looping players are reclaimed by CradleLoader (<c>Dispose</c>) when finished; all are stopped and reclaimed when the world unloads. Do not use a player after it has been reclaimed.
                /// </summary>
                /// <param name="cue">Sound cue name.</param>
                /// <param name="loop">Loop playback; see above.</param>
                /// <exception cref="ArgumentException"><paramref name="cue"/> is empty.</exception>
                public static SndPlayer Play(string cue, bool loop = false)
                {
                    if (string.IsNullOrEmpty(cue))
                    {
                        throw new ArgumentException("Cue cannot be empty.", nameof(cue));
                    }

                    return GameAudioRuntime.Play(cue, loop);
                }

                /// <summary>
                /// Stops and reclaims a player returned by <see cref="Play"/>; use it to stop looping sounds. Returns <c>false</c> if the player was not created by <see cref="Play"/> or was already reclaimed.
                /// </summary>
                public static bool Stop(SndPlayer player) => GameAudioRuntime.Stop(player);

                /// <summary>Background music. Before the audio system is initialized (foreground player built), control operations return <c>false</c> and reads return empty values.</summary>
                public static class Bgm
                {
                    /// <summary>Loads the given background music resource. <paramref name="timing"/> is the audio sheet it belongs to.</summary>
                    /// <exception cref="ArgumentException"><paramref name="cue"/> is empty.</exception>
                    public static bool Load(string timing, string cue)
                    {
                        RequireCue(cue);
                        return Control(() => BGM.load(timing, cue, true));
                    }

                    /// <summary>Starts playing the loaded background music.</summary>
                    public static bool Play() => Control(static () => BGM.play(0f));

                    /// <summary>Stops the current background music.</summary>
                    public static bool Stop() => Control(static () => BGM.stop(false, true));

                    /// <summary>Fades the current background music in over <paramref name="seconds"/> seconds.</summary>
                    public static bool FadeIn(float seconds) => Control(() => BGM.fadein(100f, ToFrames(seconds)));

                    /// <summary>Fades the current background music out to a stop over <paramref name="seconds"/> seconds.</summary>
                    public static bool FadeOut(float seconds) => Control(() => BGM.fadeout(0f, ToFrames(seconds), true));

                    /// <summary>Replaces the current background music with the given track; when <paramref name="immediate"/> is true it switches directly without fading.</summary>
                    /// <exception cref="ArgumentException"><paramref name="cue"/> is empty.</exception>
                    public static bool Replace(string timing, string cue, bool immediate = false)
                    {
                        RequireCue(cue);
                        return Control(() =>
                        {
                            BGM.load(timing, cue, true);
                            float fade = immediate ? 0f : DefaultFadeFrames;
                            BGM.replace(fade, fade, true, true);
                        });
                    }

                    /// <summary>Whether background music is currently playing.</summary>
                    public static bool IsPlaying => BGM.CurPl != null && BGM.isFrontPlaying();

                    /// <summary>Gets the track info of the current foreground background music; <c>null</c> when there is no track.</summary>
                    public static GameBgmTrack CurrentTrack
                    {
                        get
                        {
                            if (BGM.CurPl == null)
                            {
                                return null;
                            }

                            BGM.getFrontBgm(out string timing, out string cue);
                            return string.IsNullOrEmpty(cue) ? null : new GameBgmTrack(timing, cue);
                        }
                    }

                    /// <summary>Fade frame count when no duration is given (2 seconds).</summary>
                    const float DefaultFadeFrames = 120f;

                    /// <summary>The game's fade parameters are in frames (60 frames = 1 second); public signatures use seconds, converted once here.</summary>
                    static float ToFrames(float seconds) => seconds <= 0f ? 0f : seconds * 60f;

                    static void RequireCue(string cue)
                    {
                        if (string.IsNullOrEmpty(cue))
                        {
                            throw new ArgumentException("Cue cannot be empty.", nameof(cue));
                        }
                    }

                    static bool Control(Action action)
                    {
                        if (BGM.CurPl == null)
                        {
                            return false;
                        }

                        action();
                        return true;
                    }
                }
            }

            /// <summary>
            /// All are static events with a <c>null</c> sender and vanilla objects in the payload. Events about a single object (an actor being hit, items entering a storage) are static too; filter by the object in the payload.
            /// </summary>
            /// <remarks>
            /// <para>
            /// Events are dispatched synchronously inside the vanilla call stack at the moment the game writes, so objects in the payload are always valid then. So do no heavy work in callbacks and do not trigger the same kind of event again;
            /// if a callback changes the same state again, the new change is dispatched nested on the spot (no queuing, no merging), and mishandling it recurses forever. For work that must wait until the vanilla flow finishes, schedule it for the next frame yourself.
            /// </para>
            /// <para>
            /// An exception thrown by one handler goes to the error log without affecting other handlers or interrupting the vanilla flow.
            /// State changes while a new game or load rebuilds the whole world (balances, weather, plugins, skills, actor states, etc.) are not published: initial values from a save are not changes.
            /// There is no automatic unsubscription; mods <c>-=</c> themselves when unloading.
            /// </para>
            /// </remarks>
            public static class Callbacks
            {
                // -- World lifecycle and saves -------------------------------------------------

                /// <summary>
                /// Fires after the world is built: a new game or load (including loading from the game menu) fires it only once, with save data and inventory in place; the map opens afterwards (see <see cref="MapChanged"/>).
                /// The player is not on a map yet, so <see cref="World.CurrentPlayer"/> is <c>null</c>. The player is placed after the map opens, and may still be <c>null</c> in the <see cref="MapChanged"/> for opening the new map;
                /// null-check before touching the player, and if <c>null</c> try again next frame.
                /// </summary>
                public static event EventHandler<WorldStartedEventArgs> WorldStarted
                {
                    add => GameCallbackChannels.WorldStarted.Add(value);
                    remove => GameCallbackChannels.WorldStarted.Remove(value);
                }

                /// <summary>Fires before the world unloads: back to title, or before loading from the game menu drops the current world. Paired with <see cref="WorldStarted"/>.</summary>
                public static event EventHandler<WorldEndedEventArgs> WorldEnded
                {
                    add => GameCallbackChannels.WorldEnded.Add(value);
                    remove => GameCallbackChannels.WorldEnded.Remove(value);
                }

                /// <summary>Fires after loading a save fails (the game then falls back to a new game, and <c>IsFromSave</c> of <see cref="WorldStarted"/> is <c>false</c>).</summary>
                public static event EventHandler<SaveFailedEventArgs> SaveFailed
                {
                    add => GameCallbackChannels.SaveFailed.Add(value);
                    remove => GameCallbackChannels.SaveFailed.Remove(value);
                }

                /// <summary>Fires after a save file write ends; see <c>Succeeded</c> for success.</summary>
                public static event EventHandler<SaveWrittenEventArgs> SaveWritten
                {
                    add => GameCallbackChannels.SaveWritten.Add(value);
                    remove => GameCallbackChannels.SaveWritten.Remove(value);
                }

                /// <summary>Fires after the autosave flow ends.</summary>
                public static event EventHandler<AutosaveCompletedEventArgs> AutosaveCompleted
                {
                    add => GameCallbackChannels.AutosaveCompleted.Add(value);
                    remove => GameCallbackChannels.AutosaveCompleted.Remove(value);
                }

                // -- Language and input ---------------------------------------------

                /// <summary>Fires after the game language switch completes.</summary>
                public static event EventHandler<LocaleChangedEventArgs> LocaleChanged
                {
                    add => GameCallbackChannels.LocaleChanged.Add(value);
                    remove => GameCallbackChannels.LocaleChanged.Remove(value);
                }

                /// <summary>Fires after any input action is pressed.</summary>
                public static event EventHandler<ActionPressedEventArgs> ActionPressed
                {
                    add => GameCallbackChannels.ActionPressed.Add(value);
                    remove => GameCallbackChannels.ActionPressed.Remove(value);
                }

                /// <summary>Fires after any input action is released.</summary>
                public static event EventHandler<ActionReleasedEventArgs> ActionReleased
                {
                    add => GameCallbackChannels.ActionReleased.Add(value);
                    remove => GameCallbackChannels.ActionReleased.Remove(value);
                }

                // -- Maps --------------------------------------------------------

                /// <summary>Fires after the current map changes. The game changes maps in two steps: first closing the old map (<c>Current</c> is <c>null</c>), then opening the new one (<c>Previous</c> is <c>null</c>), so one map change fires twice; returning to title fires only the close. The open fires in the middle of the vanilla map change flow, and the player may not be placed yet.</summary>
                public static event EventHandler<MapChangedEventArgs> MapChanged
                {
                    add => GameCallbackChannels.MapChanged.Add(value);
                    remove => GameCallbackChannels.MapChanged.Remove(value);
                }

                /// <summary>Fires from the loader's late frame pump once per current map entry, after the transfer finishes, the map is prepared and the player is placed.</summary>
                public static event EventHandler<MapEventArgs> PlayerMapReady
                {
                    add => GameCallbackChannels.PlayerMapReady.Add(value);
                    remove => GameCallbackChannels.PlayerMapReady.Remove(value);
                }

                /// <summary>Fires after any map finishes closing (including non-current maps such as submaps; filter by <c>Map</c>).</summary>
                public static event EventHandler<MapEventArgs> MapClosed
                {
                    add => GameCallbackChannels.MapClosed.Add(value);
                    remove => GameCallbackChannels.MapClosed.Remove(value);
                }

                /// <summary>Fires after the current map's action logic finishes initializing (once after opening, and again after the texture atlas is rebuilt).</summary>
                public static event EventHandler<MapEventArgs> MapActionInitialized
                {
                    add => GameCallbackChannels.MapActionInitialized.Add(value);
                    remove => GameCallbackChannels.MapActionInitialized.Remove(value);
                }

                /// <summary>Fires after the current map's action logic closes (on map close and on texture atlas rebuild).</summary>
                public static event EventHandler<MapEventArgs> MapActionClosed
                {
                    add => GameCallbackChannels.MapActionClosed.Add(value);
                    remove => GameCallbackChannels.MapActionClosed.Remove(value);
                }

                // -- Day/night, weather, danger level -------------------------------------------------

                /// <summary>Fires after the day/night state changes.</summary>
                public static event EventHandler<DayNightChangedEventArgs> DayNightChanged
                {
                    add => GameCallbackChannels.DayNightChanged.Add(value);
                    remove => GameCallbackChannels.DayNightChanged.Remove(value);
                }

                /// <summary>Fires after the night level changes.</summary>
                public static event EventHandler<NightLevelChangedEventArgs> NightLevelChanged
                {
                    add => GameCallbackChannels.NightLevelChanged.Add(value);
                    remove => GameCallbackChannels.NightLevelChanged.Remove(value);
                }

                /// <summary>Fires after the danger level changes.</summary>
                public static event EventHandler<DangerLevelChangedEventArgs> DangerLevelChanged
                {
                    add => GameCallbackChannels.DangerLevelChanged.Add(value);
                    remove => GameCallbackChannels.DangerLevelChanged.Remove(value);
                }

                /// <summary>Fires after the current weather combination changes.</summary>
                public static event EventHandler<WeatherChangedEventArgs> WeatherChanged
                {
                    add => GameCallbackChannels.WeatherChanged.Add(value);
                    remove => GameCallbackChannels.WeatherChanged.Remove(value);
                }

                // -- Story events and menus ---------------------------------------------------

                /// <summary>Fires when a story event passes its opening check and actually starts running; merely being queued on the event stack does not count.</summary>
                public static event EventHandler<StoryEventArgs> EventOpened
                {
                    add => GameCallbackChannels.EventOpened.Add(value);
                    remove => GameCallbackChannels.EventOpened.Remove(value);
                }

                /// <summary>Fires after a story event that fired <see cref="EventOpened"/> ends. Vanilla finishing normally, being stopped and being switched away all go through the same exit and cannot be told apart, so the payload carries no such distinction.</summary>
                public static event EventHandler<StoryEventArgs> EventClosed
                {
                    add => GameCallbackChannels.EventClosed.Add(value);
                    remove => GameCallbackChannels.EventClosed.Remove(value);
                }

                /// <summary>Fires after the game menu finishes opening.</summary>
                public static event EventHandler<GameMenuEventArgs> GameMenuOpened
                {
                    add => GameCallbackChannels.GameMenuOpened.Add(value);
                    remove => GameCallbackChannels.GameMenuOpened.Remove(value);
                }

                /// <summary>Fires after the game menu closes; paired with <see cref="GameMenuOpened"/>, and not fired when the game calls close on an already closed menu.</summary>
                public static event EventHandler<GameMenuEventArgs> GameMenuClosed
                {
                    add => GameCallbackChannels.GameMenuClosed.Add(value);
                    remove => GameCallbackChannels.GameMenuClosed.Remove(value);
                }

                // -- Items, storages and currency --------------------------------------------------

                /// <summary>Fires after an item is recorded as obtained (the game's <c>NelItemManager.getItem</c>).</summary>
                public static event EventHandler<ItemObtainedEventArgs> ItemObtained
                {
                    add => GameCallbackChannels.ItemObtained.Add(value);
                    remove => GameCallbackChannels.ItemObtained.Remove(value);
                }

                /// <summary>Fires after a drop is spawned on the map.</summary>
                public static event EventHandler<DropCreatedEventArgs> DropCreated
                {
                    add => GameCallbackChannels.DropCreated.Add(value);
                    remove => GameCallbackChannels.DropCreated.Remove(value);
                }

                /// <summary>Fires after items are actually added to any storage (dry runs do not count); filter by <c>Storage</c>.</summary>
                public static event EventHandler<InventoryChangedEventArgs> ItemAdded
                {
                    add => GameCallbackChannels.ItemAdded.Add(value);
                    remove => GameCallbackChannels.ItemAdded.Remove(value);
                }

                /// <summary>Fires after items are actually removed from any storage; the count is computed from the before/after difference.</summary>
                public static event EventHandler<InventoryChangedEventArgs> ItemRemoved
                {
                    add => GameCallbackChannels.ItemRemoved.Add(value);
                    remove => GameCallbackChannels.ItemRemoved.Remove(value);
                }

                /// <summary>Fires after an item transfer between two storages completes.</summary>
                public static event EventHandler<ItemsTransferredEventArgs> ItemsTransferred
                {
                    add => GameCallbackChannels.ItemsTransferred.Add(value);
                    remove => GameCallbackChannels.ItemsTransferred.Remove(value);
                }

                /// <summary>Fires after a non-empty storage is cleared; not fired when it was already empty, during a new game/load rebuild, or on whole overwrites by <c>copyFrom</c>/<c>readBinaryFrom</c>.</summary>
                public static event EventHandler<StorageClearedEventArgs> StorageCleared
                {
                    add => GameCallbackChannels.StorageCleared.Add(value);
                    remove => GameCallbackChannels.StorageCleared.Remove(value);
                }

                /// <summary>Fires after an item is actually used (non-zero result code).</summary>
                public static event EventHandler<ItemUsedEventArgs> ItemUsed
                {
                    add => GameCallbackChannels.ItemUsed.Add(value);
                    remove => GameCallbackChannels.ItemUsed.Remove(value);
                }

                /// <summary>Fires after any currency balance actually changes.</summary>
                public static event EventHandler<MoneyChangedEventArgs> MoneyChanged
                {
                    add => GameCallbackChannels.MoneyChanged.Add(value);
                    remove => GameCallbackChannels.MoneyChanged.Remove(value);
                }

                // -- Quests and story flags ---------------------------------------------------

                /// <summary>Fires after a quest first enters the tracking list.</summary>
                public static event EventHandler<QuestChangedEventArgs> QuestStarted
                {
                    add => GameCallbackChannels.QuestStarted.Add(value);
                    remove => GameCallbackChannels.QuestStarted.Remove(value);
                }

                /// <summary>
                /// Fires after a quest phase actually changes, covering every vanilla path that changes phases; also fires when the game rolls the phase back because collected items are short.
                /// The event fires midway through the vanilla phase-changing method, which then still processes the quest list by precomputed indices: do not add or remove quests in the callback; schedule that for the next frame.
                /// </summary>
                public static event EventHandler<QuestChangedEventArgs> QuestUpdated
                {
                    add => GameCallbackChannels.QuestUpdated.Add(value);
                    remove => GameCallbackChannels.QuestUpdated.Remove(value);
                }

                /// <summary>Fires after a quest phase first reaches the finished phase (right after the <see cref="QuestUpdated"/> of the same change).</summary>
                public static event EventHandler<QuestChangedEventArgs> QuestCompleted
                {
                    add => GameCallbackChannels.QuestCompleted.Add(value);
                    remove => GameCallbackChannels.QuestCompleted.Remove(value);
                }

                /// <summary>Fires after a quest's progress row is actually removed; not fired when nothing was removed.</summary>
                public static event EventHandler<QuestRemovedEventArgs> QuestRemoved
                {
                    add => GameCallbackChannels.QuestRemoved.Add(value);
                    remove => GameCallbackChannels.QuestRemoved.Remove(value);
                }

                /// <summary>Fires after the highlighted quest at the top of the quest bar changes.</summary>
                public static event EventHandler<FocusedQuestChangedEventArgs> FocusedQuestChanged
                {
                    add => GameCallbackChannels.FocusedQuestChanged.Add(value);
                    remove => GameCallbackChannels.FocusedQuestChanged.Remove(value);
                }

                /// <summary>Fires after a story flag value actually changes.</summary>
                public static event EventHandler<StoryFlagChangedEventArgs> StoryFlagChanged
                {
                    add => GameCallbackChannels.StoryFlagChanged.Add(value);
                    remove => GameCallbackChannels.StoryFlagChanged.Remove(value);
                }

                // -- Audio --------------------------------------------------------

                /// <summary>Fires after the current background music track changes.</summary>
                public static event EventHandler<BgmChangedEventArgs> BgmChanged
                {
                    add => GameCallbackChannels.BgmChanged.Add(value);
                    remove => GameCallbackChannels.BgmChanged.Remove(value);
                }

                /// <summary>Fires after the background music play/stop state changes. Playback state is advanced by the CRI player itself with no managed write point, so it is read in the game's per-frame BGM update.</summary>
                public static event EventHandler<BgmPlaybackChangedEventArgs> BgmPlaybackChanged
                {
                    add => GameCallbackChannels.BgmPlaybackChanged.Add(value);
                    remove => GameCallbackChannels.BgmPlaybackChanged.Remove(value);
                }

                /// <summary>Fires after a sound played through <see cref="Audio.Play"/> starts successfully.</summary>
                public static event EventHandler<SoundPlayedEventArgs> SoundPlayed
                {
                    add => GameCallbackChannels.SoundPlayed.Add(value);
                    remove => GameCallbackChannels.SoundPlayed.Remove(value);
                }

                /// <summary>Fires after any volume channel's value changes.</summary>
                public static event EventHandler<VolumeChangedEventArgs> VolumeChanged
                {
                    add => GameCallbackChannels.VolumeChanged.Add(value);
                    remove => GameCallbackChannels.VolumeChanged.Remove(value);
                }

                // -- Actors and combat (shared by all actors; filter by Target) -------------------------------

                /// <summary>Fires after a top-level damage resolution (<c>applyDamage</c>) on the player or an enemy causes actual loss.</summary>
                public static event EventHandler<DamageAppliedEventArgs> DamageApplied
                {
                    add => GameCallbackChannels.DamageApplied.Add(value);
                    remove => GameCallbackChannels.DamageApplied.Remove(value);
                }

                /// <summary>Fires after any actor actually loses HP.</summary>
                public static event EventHandler<HpDamageAppliedEventArgs> HpDamageApplied
                {
                    add => GameCallbackChannels.HpDamageApplied.Add(value);
                    remove => GameCallbackChannels.HpDamageApplied.Remove(value);
                }

                /// <summary>Fires after any actor actually loses MP.</summary>
                public static event EventHandler<MpDamageAppliedEventArgs> MpDamageApplied
                {
                    add => GameCallbackChannels.MpDamageApplied.Add(value);
                    remove => GameCallbackChannels.MpDamageApplied.Remove(value);
                }

                /// <summary>Fires after any actor actually recovers HP or MP.</summary>
                public static event EventHandler<RecoveryAppliedEventArgs> RecoveryApplied
                {
                    add => GameCallbackChannels.RecoveryApplied.Add(value);
                    remove => GameCallbackChannels.RecoveryApplied.Remove(value);
                }

                /// <summary>Fires after knockback velocity is applied to the player or an enemy.</summary>
                public static event EventHandler<KnockbackAppliedEventArgs> KnockbackApplied
                {
                    add => GameCallbackChannels.KnockbackApplied.Add(value);
                    remove => GameCallbackChannels.KnockbackApplied.Remove(value);
                }

                /// <summary>Fires after any actor gains a new status effect.</summary>
                public static event EventHandler<StatusChangedEventArgs> StatusAdded
                {
                    add => GameCallbackChannels.StatusAdded.Add(value);
                    remove => GameCallbackChannels.StatusAdded.Remove(value);
                }

                /// <summary>Fires after an existing status effect on any actor is refreshed.</summary>
                public static event EventHandler<StatusChangedEventArgs> StatusRefreshed
                {
                    add => GameCallbackChannels.StatusRefreshed.Add(value);
                    remove => GameCallbackChannels.StatusRefreshed.Remove(value);
                }

                /// <summary>Fires after a status effect is removed from any actor.</summary>
                public static event EventHandler<StatusChangedEventArgs> StatusRemoved
                {
                    add => GameCallbackChannels.StatusRemoved.Add(value);
                    remove => GameCallbackChannels.StatusRemoved.Remove(value);
                }

                /// <summary>Fires after the player state machine's state actually changes.</summary>
                public static event EventHandler<PlayerStateChangedEventArgs> PlayerStateChanged
                {
                    add => GameCallbackChannels.PlayerStateChanged.Add(value);
                    remove => GameCallbackChannels.PlayerStateChanged.Remove(value);
                }

                /// <summary>Fires after the player enters the death state.</summary>
                public static event EventHandler<PlayerEventArgs> PlayerDied
                {
                    add => GameCallbackChannels.PlayerDied.Add(value);
                    remove => GameCallbackChannels.PlayerDied.Remove(value);
                }

                /// <summary>Fires after the player recovers from the death state.</summary>
                public static event EventHandler<PlayerEventArgs> PlayerRevived
                {
                    add => GameCallbackChannels.PlayerRevived.Add(value);
                    remove => GameCallbackChannels.PlayerRevived.Remove(value);
                }

                /// <summary>Fires after an enemy state machine's state actually changes.</summary>
                public static event EventHandler<EnemyStateChangedEventArgs> EnemyStateChanged
                {
                    add => GameCallbackChannels.EnemyStateChanged.Add(value);
                    remove => GameCallbackChannels.EnemyStateChanged.Remove(value);
                }

                /// <summary>Fires after an enemy enters the death state.</summary>
                public static event EventHandler<EnemyDiedEventArgs> EnemyDied
                {
                    add => GameCallbackChannels.EnemyDied.Add(value);
                    remove => GameCallbackChannels.EnemyDied.Remove(value);
                }

                /// <summary>
                /// Fires when the running fight at a battle point is won, before the fight closes: the game's victory follows, or for a point marked with
                /// <see cref="Battles.SetQuietVictory"/> an end without victory. Not fired for a fight ended by <see cref="Battles.Close"/> or lost.
                /// </summary>
                public static event EventHandler<BattleWonEventArgs> BattleWon
                {
                    add => GameCallbackChannels.BattleWon.Add(value);
                    remove => GameCallbackChannels.BattleWon.Remove(value);
                }

                // -- Plugins and skills -----------------------------------------------------

                /// <summary>Fires after a plugin's obtained or enabled state actually changes; the vanilla recalculation has finished by dispatch time.</summary>
                public static event EventHandler<EnhancerChangedEventArgs> EnhancerChanged
                {
                    add => GameCallbackChannels.EnhancerChanged.Add(value);
                    remove => GameCallbackChannels.EnhancerChanged.Remove(value);
                }

                /// <summary>Fires after a skill's obtained, enabled or control mode state actually changes; the vanilla skill connection recalculation has finished by dispatch time.</summary>
                public static event EventHandler<SkillChangedEventArgs> SkillChanged
                {
                    add => GameCallbackChannels.SkillChanged.Add(value);
                    remove => GameCallbackChannels.SkillChanged.Remove(value);
                }
            }
        }
    }
}
