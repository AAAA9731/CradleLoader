using System;
using CradleLoader.Save.Runtime;
using CradleLoader.Save.Serialization;

namespace CradleLoader.Save
{
    /// <summary>
    /// 一个已注册分区的长期句柄。模组把它存成 <c>static readonly</c>，全程通过
    /// <see cref="Current"/> 访问自己的存档数据。
    /// </summary>
    public sealed class SaveHandle<T> : ISaveHandle
        where T : class, ICLSaveData
    {
        readonly Func<T> factory;

        internal SaveHandle(string id, ushort version, Func<T> factory)
        {
            Id = id;
            Version = version;
            this.factory = factory;
            Reset();
        }

        /// <summary>注册时给定的全局唯一分区 ID。</summary>
        public string Id { get; }

        /// <summary>当前模组代码所用的 schema 版本，写进存档供以后迁移用。</summary>
        public ushort Version { get; }

        /// <summary>
        /// 当前这一局的数据实例，永不为 <c>null</c>。新游戏和每次读档都会换成新实例，
        /// 所以缓存这个引用是不安全的——每次都从句柄取。
        /// </summary>
        public T Current { get; private set; }

        /// <summary>本局的数据是否真的来自存档；老存档或全新游戏为 <c>false</c>。</summary>
        public bool WasLoaded { get; private set; }

        /// <summary>
        /// <see cref="Current"/> 换成另一份数据之后触发：开新游戏、读档（含版本迁移）完成，或显式丢弃了这个分区。
        /// 在换数据发生时排队，于下一次回调派发时在主线程调用；sender 是这个句柄。
        /// </summary>
        public event EventHandler Replaced;

        // 换实例的时机由 CradleLoader.Save 的生命周期决定，不开放给模组自行触发。
        void ISaveHandle.ResetToDefault() => Reset();

        void Reset()
        {
            Current = factory()
                ?? throw new CLSaveException($"分区 {Id} 的工厂返回了 null。");
            WasLoaded = false;
        }

        byte[] ISaveHandle.WritePayload() =>
            JsonWriter.WriteToUtf8(SaveArchive.WriteRoot(Current, Id, Version));

        void ISaveHandle.ReadPayload(byte[] payload, ushort storedVersion)
        {
            SaveArchive.ReadRoot(Current, JsonReader.ReadUtf8(payload), Id, storedVersion);
            WasLoaded = true;
        }

        void ISaveHandle.RunAfterLoad(ushort storedVersion) =>
            SaveArchive.RunAfterLoad(Current, Id, storedVersion);

        void ISaveHandle.NotifyReplaced()
        {
            if (Replaced != null)
            {
                // 排到下一次回调派发，避开读档中途。
                Infra.CallbackRuntime.Enqueue(RaiseReplaced);
            }
        }

        void RaiseReplaced()
        {
            EventHandler handlers = Replaced;
            if (handlers == null)
            {
                return;
            }

            // 逐个调用：一个订阅者抛异常不该让后面的收不到。
            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((EventHandler)handler)(this, EventArgs.Empty);
                }
                catch (Exception ex)
                {
                    CLAPI.Errors.Report(ex, $"SaveHandle({Id}).Replaced", handler.Method?.DeclaringType?.Assembly);
                }
            }
        }
    }
}
