using System;

namespace CradleLoader.Crafting
{
    /// <summary>
    /// 标在 VS 从 .cct 生成的类上。类要有 <c>public static string Xml</c>，内容是 .cct 原文（<see cref="Authoring.CctDocument"/> 的格式）。
    /// 一个程序集可以有多张表；同一个模组的配方 Id 在所有表里不能重复。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class CLCraftTableAttribute : Attribute
    {
    }
}
