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
            /// Skills (the game's <c>PrSkill</c>): catalog lookup, and the obtain/remove/enable/control-mode writes that must maintain vanilla invariants.
            /// Skill definitions are built once at asset load and not rebuilt on new game/load; state changes (by anyone) publish <see cref="Callbacks.SkillChanged"/>.
            /// </summary>
            public static class Skills
            {
                /// <summary>
                /// The vanilla save shifts <c>manip_bits</c> left by one into a single byte (<c>SkillManager.writeBinaryTo</c>: <c>(new_icon?1:0) | (manip_bits &lt;&lt; 1)</c>),
                /// so only control options 0..5, which fit, are accepted.
                /// </summary>
                const int LastPersistedManipulationOption = 5;

                /// <summary>Gets a skill definition by stable key name; <c>null</c> when the current game version lacks the skill or the catalog is not loaded yet.</summary>
                public static PrSkill Find(string skillKey)
                    => string.IsNullOrEmpty(skillKey) || SkillManager.getSkillDictionary() == null ? null : SkillManager.Get(skillKey);

                /// <summary>Gets all skills defined by the current game version, in the vanilla catalog's enumeration order; an empty list before the catalog is initialized.</summary>
                public static IReadOnlyList<PrSkill> GetAll()
                {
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
                /// Whether the current save has obtained the skill: the definition-level <c>visible</c>/<c>first_visible</c>.
                /// Not <c>M2PrSkill.isObtained(SKILL_TYPE)</c>, which answers "can this kind of action be used", not "has this definition been obtained".
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> is <c>null</c>.</exception>
                public static bool IsObtained(PrSkill skill)
                {
                    Require(skill);
                    return skill.visible || skill.first_visible;
                }

                /// <summary>Number of configurable control modes for the skill (that fit in the save); 0 when there are none.</summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> is <c>null</c>.</exception>
                public static int GetManipulationCount(PrSkill skill)
                {
                    Require(skill);
                    return skill.manip_max <= 1 ? 0 : Math.Min((int)skill.manip_max, LastPersistedManipulationOption + 1);
                }

                /// <summary>
                /// Obtains the skill: the first time goes through the game's <c>PrSkill.Obtain(!enable)</c> (the game sets the default control mode and recalculates connections itself);
                /// when already obtained it is not obtained again, but with <paramref name="enable"/> <c>true</c> it is still made sure to be enabled. Returns whether state actually changed.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> is <c>null</c>.</exception>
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
                            // do_not_enable means the opposite of enable.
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

                /// <summary>Removes the skill and clears its enabled state (the game's <c>ReleaseObtain</c>). Returns <c>false</c> when not obtained or for <c>first_visible</c> skills (the game does not allow removing them).</summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> is <c>null</c>.</exception>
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
                /// Enables or disables the skill and recalculates skill connections. Returns <c>false</c> when not obtained, already in the target state, asked to disable an <c>always_enable</c> skill,
                /// or when a vanilla event/menu currently forbids changing skills. When enabling with no control mode lit, the default bit is set (matching the game's fix-up on load).
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> is <c>null</c>.</exception>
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
                /// Changes the given control mode and recalculates skill connections; returns <c>false</c> when not obtained, the skill is not enabled, already in the target state, or the game currently forbids changes.
                /// For skills with <c>manip_multi</c> <c>false</c>, enabling one option turns off the others; the last option of an enabled skill cannot be turned off.
                /// </summary>
                /// <exception cref="ArgumentNullException"><paramref name="skill"/> is <c>null</c>.</exception>
                /// <exception cref="ArgumentOutOfRangeException"><paramref name="option"/> exceeds <see cref="GetManipulationCount"/>.</exception>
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
                        // Single-choice skill: clear all option bits first (keeping bit 0, enabled), then light this one.
                        next = (byte)((skill.manip_multi ? before : before & 1) | mask);
                    }
                    else
                    {
                        // An enabled skill must not end up with zero control modes.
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

                /// <summary>Writes the <c>enabled</c> bit; when enabling with no control mode lit, sets the default bit.</summary>
                static void ApplyEnabled(PrSkill skill, bool enabled)
                {
                    skill.enabled = enabled;
                    if (enabled && skill.manip_max > 1 && (skill.manip_bits & 0xFE) == 0)
                    {
                        byte defaults = (byte)(skill.manip_default_bits & 0xFE);
                        skill.manip_bits |= defaults != 0 ? defaults : (byte)2;
                    }
                }

                /// <summary>Whether a vanilla menu/event currently forbids changing skills; same source as the first gate in <c>UiSkillManageBox.fnClickCheckboxEnable</c>.</summary>
                static bool IsEditingBlocked() => evt.EV.isStoppingGameHandle();
            }
        }
    }
}
