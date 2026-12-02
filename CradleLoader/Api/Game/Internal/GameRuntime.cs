namespace CradleLoader.API
{
    /// <summary>
    /// v2 游戏层的实例生命周期收尾。状态变化一律由补丁在原版写入的那一刻发布（见 <see cref="GameStateWatch"/>
    /// 与各个回调补丁），这里只剩不对应任何游戏事件的回收工作。
    /// </summary>
    internal static class GameRuntime
    {
        /// <summary>由 <see cref="GameSessionRuntime.Pump"/> 每帧调用，在回调派发之前。</summary>
        internal static void Pump()
        {
            // CRI 播放器播完没有托管层回调，只能逐帧问它还响不响，响完的回收掉。不发布任何事件。
            GameAudioRuntime.Pump();
        }

        /// <summary>低频清理：把已经失效的包装器从各张表里丢掉。</summary>
        internal static void Sweep()
        {
            GameCharacter.SweepTable();
            GamePlayer.SweepPlayers();
            GameEnemy.SweepEnemies();
            GameMap.SweepMaps();
            GameMenu.SweepMenus();
            GameStorage.SweepStorages();
            GameEvent.SweepEvents();
            GameEnhancer.SweepEnhancers();
            GameSkill.SweepSkills();
        }

        /// <summary>新游戏/读档完成时的整体作废。</summary>
        internal static void ResetWorld()
        {
            GameCharacter.InvalidateAll();
            GamePlayer.InvalidateAllPlayers();
            GameEnemy.InvalidateAllEnemies();
            GameStorage.InvalidateAllStorages();
            GameQuest.InvalidateAllQuests();

            // 插件/技能的目录对象在新游戏与读档时并不重建，所以这里刻意不作废包装器（避免丢掉调用方持有的实例身份）；
            // 它们的状态基线由 GameStateWatch 在重建结束时统一刷新，读档不会产生一串初值回调。
            GameEventRuntime.Reset();
            GameAudioRuntime.ReleaseAll();
        }

        /// <summary>某一代包装器是不是还属于当前这一代地图。角色包装器的失效判据。</summary>
        internal static bool IsCurrentGeneration(GameCharacter character)
            => character != null && character.MapGeneration == GameMapLifecycle.Generation;
    }
}
