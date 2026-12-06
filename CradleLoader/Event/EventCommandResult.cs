namespace CradleLoader.Events
{
    /// <summary>事件命令处理器的返回值，决定脚本接下来怎么走。</summary>
    public enum EventCommandResult
    {
        /// <summary>命令已处理，脚本继续下一行。</summary>
        Done,

        /// <summary>不认这条命令，交回原版处理（原版也不认时按未知命令报错）。</summary>
        NotHandled,

        /// <summary>脚本停在这一行，之后反复再调处理器（大约每帧一次，第一次重试可能和首次执行在同一帧），直到返回 Wait 以外的结果；要按时间等，自己记时间或帧数。等待中的结果只用于结束等待：Error 仍记日志，NotHandled 不再交回原版。</summary>
        Wait,

        /// <summary>处理失败：记一条带命令名和参数的错误日志，脚本继续下一行。</summary>
        Error,
    }
}
