namespace CradleLoader.Save
{
    /// <summary>可选：<see cref="CLSaveDataAttribute"/> 数据类实现它，读档后按存档里的版本迁移数据或补全成员。</summary>
    public interface ICLSaveDataLoaded
    {
        /// <summary>从存档读出数据后调用；新游戏或存档里没有这份数据时不调用。抛异常时这份数据恢复成初始值。</summary>
        /// <param name="storedVersion">存档里记录的版本，不会大于 <see cref="CLSaveDataAttribute.Version"/>。</param>
        void OnLoaded(int storedVersion);
    }
}
