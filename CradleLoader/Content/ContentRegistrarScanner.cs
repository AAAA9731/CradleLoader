using System;

namespace CradleLoader.Content
{
    /// <summary>
    /// 扫描标了 <typeparamref name="TAttr"/> 的类，逐个实例化后交给回调。只管发现和调用，
    /// 注册协议由 <typeparamref name="TRegistrar"/> 自己定。
    /// </summary>
    public static class ContentRegistrarScanner
    {
        /// <summary>
        /// 扫描 <c>CLAPI.Types.InPluginsWith&lt;TAttr&gt;()</c> 找到的类型，逐个实例化（允许非公开构造函数）并转换为
        /// <typeparamref name="TRegistrar"/>，连同触发扫描的类型一起交给 <paramref name="run"/> 处理（例如据此设置冲突判定用的"当前来源"）。
        /// 一个类型实例化或处理失败不影响其它类型；默认通过 <see cref="CLAPI.Errors"/> 上报。
        /// </summary>
        /// <returns>成功处理的类型数量。</returns>
        public static int ScanAndRun<TAttr, TRegistrar>(Action<TRegistrar, Type> run, Action<Exception, Type> onError = null)
            where TAttr : Attribute
            where TRegistrar : class
        {
            if (run == null)
            {
                throw new ArgumentNullException(nameof(run));
            }

            int count = 0;
            foreach ((Type type, TAttr _) in CLAPI.Types.InPluginsWith<TAttr>())
            {
                if (type.IsAbstract || type.IsInterface || !typeof(TRegistrar).IsAssignableFrom(type))
                {
                    continue;
                }

                try
                {
                    var registrar = (TRegistrar)Activator.CreateInstance(type, true);
                    run(registrar, type);
                    count++;
                }
                catch (Exception e)
                {
                    if (onError != null)
                    {
                        onError(e, type);
                    }
                    else
                    {
                        CLAPI.Errors.Report(e, $"Auto-registering {type.FullName}", type.Assembly);
                    }
                }
            }

            return count;
        }
    }
}
