using System;
using System.Collections.Generic;
using nel;
using CradleLoader.API;

namespace CradleLoader
{
    public static partial class CLAPI
    {
        public static partial class Game
        {
            /// <summary>
            /// 技能（原版 <c>PrSkill</c>）：目录查找，以及获得/移除/启用/操作方式这几个要维护原版不变量的写操作。
            /// 技能定义在资源加载时建一次，新游戏/读档不重建；状态变化（不论谁改的）发 <see cref="Callbacks.SkillChanged"/>。
            /// </summary>
            public static class Skills
            {
                /// <summary>
                /// 原版存档把 <c>manip_bits</c> 左移一位后写进<b>单个字节</b>
                /// （<c>SkillManager.writeBinaryTo</c>：<c>(new_icon?1:0) | (manip_bits &lt;&lt; 1)</c>），
                /// 所以只认能稳定保存的操作选项 0..5。
                /// </summary>
                const int LastPersistedManipulationOption = 5;

                /// <summary>按稳定键名取得技能定义；当前游戏版本没有该技能、或目录还没读进来时返回 <c>null</c>。</summary>
                public static PrSkill Find(string skillKey)
                    => string.IsNullOrEmpty(skillKey) || SkillManager.getSkillDictionary() == null ? null : SkillManager.Get(skillKey);

                /// <summary>取得当前游戏版本定义的全部技能，保持原版目录的枚举顺序；目录还没初始化时返回空列表。</summary>
                public static IReadOnlyList<PrSkill> GetAll()
                {
                    // var 而非具名类型：目录容器 NDic<> 住在原版自己的命名空间里。
                    var definitions = SkillManager.getSkillDictionary();
                    if (definitions == null)
                    {
                        return Array.Empty<PrSkill>();
                    }

                    var result = new List<PrSkill>();
                    foreach (KeyValuePair<string, PrSkill> entry in definitions)
                    {
                        if (entry.Value != null)
                        {
                            result.Add(entry.Value);
                        }
                    }

                    return result;
                }

                /// <summary>
                /// 当前存档是否已经获得该技能：定义层的 <c>visible</c>/<c>first_visible</c>。
                /// 不用 <c>M2PrSkill.isObtained(SKILL_TYPE)</c>——那个回答的是"能不能用这类动作"，不是"这条定义有没有拿到"。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> 为 <c>null</c>。</exception>
                public static bool IsObtained(PrSkill skill)
                {
                    Require(skill);
                    return skill.visible || skill.first_visible;
                }

                /// <summary>该技能可配置（且能存进存档）的操作方式数量；没有可配置项时为 0。</summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> 为 <c>null</c>。</exception>
                public static int GetManipulationCount(PrSkill skill)
                {
                    Require(skill);
                    return skill.manip_max <= 1 ? 0 : Math.Min((int)skill.manip_max, LastPersistedManipulationOption + 1);
                }

                /// <summary>
                /// 获得该技能：首次获得走原版 <c>PrSkill.Obtain(!enable)</c>（原版自己设默认操作方式并重算连接）；
                /// 已获得时不重复获得，但 <paramref name="enable"/> 为 <c>true</c> 时仍确保它处于启用状态。返回状态是否实际发生了变化。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> 为 <c>null</c>。</exception>
                public static bool Obtain(PrSkill skill, bool enable = true)
                {
                    bool wasObtained = IsObtained(skill);
                    bool wasEnabled = skill.enabled;
                    if (wasObtained && (!enable || wasEnabled))
                    {
                        return false;
                    }

                    SkillStateWatch.Instance.Enter();
                    try
                    {
                        if (!wasObtained)
                        {
                            // do_not_enable 与 enable 语义相反。
                            skill.Obtain(!enable);
                        }
                        else
                        {
                            ApplyEnabled(skill, true);
                        }

                        M2PrSkill.resetSkillConnectionWhole();
                    }
                    finally
                    {
                        SkillStateWatch.Instance.Exit();
                    }

                    return IsObtained(skill) != wasObtained || skill.enabled != wasEnabled;
                }

                /// <summary>移除该技能并清除启用状态（原版 <c>ReleaseObtain</c>）。没有获得、或 <c>first_visible</c> 的技能（原版不许移除）返回 <c>false</c>。</summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> 为 <c>null</c>。</exception>
                public static bool Revoke(PrSkill skill)
                {
                    if (!IsObtained(skill) || skill.first_visible)
                    {
                        return false;
                    }

                    SkillStateWatch.Instance.Enter();
                    try
                    {
                        skill.ReleaseObtain();
                        M2PrSkill.resetSkillConnectionWhole();
                    }
                    finally
                    {
                        SkillStateWatch.Instance.Exit();
                    }

                    return !IsObtained(skill);
                }

                /// <summary>
                /// 启用或禁用该技能并重算技能连接。未获得、已经是目标状态、<c>always_enable</c> 的技能要求禁用、
                /// 或原版事件/菜单当前禁止改动技能时返回 <c>false</c>。启用时若一个操作方式都没点亮，补上默认位（与原版读档的修补一致）。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> 为 <c>null</c>。</exception>
                public static bool SetEnabled(PrSkill skill, bool enabled)
                {
                    if (!IsObtained(skill) || skill.enabled == enabled || (!enabled && skill.always_enable) || IsEditingBlocked())
                    {
                        return false;
                    }

                    SkillStateWatch.Instance.Enter();
                    try
                    {
                        ApplyEnabled(skill, enabled);
                        M2PrSkill.resetSkillConnectionWhole();
                    }
                    finally
                    {
                        SkillStateWatch.Instance.Exit();
                    }

                    return true;
                }

                /// <summary>
                /// 修改指定操作方式并重算技能连接；未获得、技能未启用、已经是目标状态或原版当前禁止改动时返回 <c>false</c>。
                /// <c>manip_multi</c> 为 <c>false</c> 的技能启用一个选项会同时关闭其它选项；已启用技能的最后一个选项不允许关闭。
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> 为 <c>null</c>。</exception>
                /// <exception cref="ArgumentOutOfRangeException"><paramref name="option"/> 超出 <see cref="GetManipulationCount"/>。</exception>
                public static bool SetManipulationEnabled(PrSkill skill, int option, bool enabled)
                {
                    int count = GetManipulationCount(skill);
                    if (option < 0 || option >= count)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(option), option, $"This skill has {count} configurable manipulation option(s).");
                    }

                    if (!IsObtained(skill) || !skill.enabled || IsEditingBlocked())
                    {
                        return false;
                    }

                    int mask = 2 << option;
                    byte before = skill.manip_bits;
                    byte next;
                    if (enabled)
                    {
                        // 单选技能：先清掉全部选项位（保留 bit 0 的 enabled），再点亮这一个。
                        next = (byte)((skill.manip_multi ? before : before & 1) | mask);
                    }
                    else
                    {
                        // 启用中的技能不能落到零个操作方式。
                        if ((before & mask) == 0 || (before & 0xFE & ~mask) == 0)
                        {
                            return false;
                        }

                        next = (byte)(before & ~mask);
                    }

                    if (next == before)
                    {
                        return false;
                    }

                    SkillStateWatch.Instance.Enter();
                    try
                    {
                        skill.manip_bits = next;
                        M2PrSkill.resetSkillConnectionWhole();
                    }
                    finally
                    {
                        SkillStateWatch.Instance.Exit();
                    }

                    return true;
                }

                static void Require(PrSkill skill)
                {
                    if (skill == null)
                    {
                        throw new ArgumentNullException(nameof(skill));
                    }
                }

                /// <summary>写 <c>enabled</c> 位；启用时若一个操作方式都没点亮，补上默认位。</summary>
                static void ApplyEnabled(PrSkill skill, bool enabled)
                {
                    skill.enabled = enabled;
                    if (enabled && skill.manip_max > 1 && (skill.manip_bits & 0xFE) == 0)
                    {
                        byte defaults = (byte)(skill.manip_default_bits & 0xFE);
                        skill.manip_bits |= defaults != 0 ? defaults : (byte)2;
                    }
                }

                /// <summary>原版菜单/事件当前是否禁止改动技能，与 <c>UiSkillManageBox.fnClickCheckboxEnable</c> 的第一道闸同源。</summary>
                static bool IsEditingBlocked() => evt.EV.isStoppingGameHandle();
            }
        }
    }
}
