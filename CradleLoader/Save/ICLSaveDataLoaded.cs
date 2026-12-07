namespace CradleLoader.Save
{
    /// <summary>Optional: implemented by a <see cref="CLSaveDataAttribute"/> data class to migrate data or fill in members by the saved version after loading.</summary>
    public interface ICLSaveDataLoaded
    {
        /// <summary>Called after the data is read from the save; not called for a new game or when the save has no such data. If it throws, this data is reset to its initial value.</summary>
        /// <param name="storedVersion">Version recorded in the save; never greater than <see cref="CLSaveDataAttribute.Version"/>.</param>
        void OnLoaded(int storedVersion);
    }
}
