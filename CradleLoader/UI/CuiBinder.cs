using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using nel;
using UnityEngine;
using XX;

namespace CradleLoader.UI
{
    /// <summary>
    /// 一次构建里的数据绑定：把视图模型的属性接到 <see cref="ICUI.BuildUI"/> 建出来的控件上，属性变了控件跟着变；
    /// 勾选、滑条、输入框、单选是双向的，玩家改了写回视图模型。生成代码在 BuildUI 开头调 <see cref="Begin"/>、结尾调 <see cref="Complete"/>。
    /// 同一个窗口再次构建或被销毁时，上一次构建的绑定全部退订。
    /// </summary>
    /// <remarks>
    /// 数据源实现了 <see cref="INotifyPropertyChanged"/> 才会跟着变，别的对象只在构建时取一次值。通知要在主线程发。
    /// 属性名为 null 或空串的通知按"所有属性都变了"处理。
    /// </remarks>
    public sealed class CuiBinder
    {
        readonly ICUI owner;
        readonly UiBoxDesigner designer;
        readonly List<Action> releases = new List<Action>();

        // 说明浮窗要的文字和颜色按按钮存着：DescriptionColor 可能比 Description 晚绑，悬停和变化时各自按按钮取。
        readonly Dictionary<aBtn, Func<string>> descriptionTexts = new Dictionary<aBtn, Func<string>>();
        readonly Dictionary<aBtn, Func<Color32?>> descriptionColors = new Dictionary<aBtn, Func<Color32?>>();

        // 构建期间块还没放完，不能重排行；显隐先记下，Complete 时一起应用。为 null 表示已经 Complete。
        List<Action> deferred = new List<Action>();

        // Complete 应用显隐时改过的面板，应用完立即重排；不在 Complete 里时为 null。
        HashSet<Designer> completing;

        // 显隐改过的面板，退订时交还给 CuiBlockVisibility。
        readonly HashSet<Designer> visibilityOwners = new HashSet<Designer>();

        bool disposed;
        bool rebuildQueued;

        // 还生效的绑定：视图模型整个换掉时（RebuildFor）要找到同一个 CUI 建在各处的内容，包括 ESC 菜单分类这种不归 CUIRuntime 管的窗口。
        static readonly List<CuiBinder> live = new List<CuiBinder>();

        CuiBinder(ICUI owner, UiBoxDesigner designer)
        {
            this.owner = owner;
            this.designer = designer;
        }

        /// <summary>开始 <paramref name="designer"/> 的一次构建：退订它上一次构建的绑定，返回这一次的。</summary>
        public static CuiBinder Begin(ICUI owner, UiBoxDesigner designer)
        {
            if (owner == null)
            {
                throw new ArgumentNullException(nameof(owner));
            }

            if (designer == null)
            {
                throw new ArgumentNullException(nameof(designer));
            }

            CuiBinderHost host = designer.GetComponent<CuiBinderHost>();
            if (host == null)
            {
                host = designer.gameObject.AddComponent<CuiBinderHost>();
            }

            var binder = new CuiBinder(owner, designer);
            host.Replace(binder);
            live.Add(binder);
            return binder;
        }

        /// <summary>
        /// 视图模型整个换成另一个对象之后调用（生成代码的 ViewModel setter 调它）：<see cref="CUIRuntime"/> 管的窗口照 <see cref="CUIRuntime.Rebuild"/>
        /// （显示中原地刷新、隐藏的拆掉），别处用这个 CUI 建的内容（ESC 菜单的分类内容区）下一帧按新视图模型重建，不再绑着旧的。
        /// </summary>
        public static void RebuildFor(ICUI owner)
        {
            if (owner == null)
            {
                return;
            }

            CUIRuntime runtime = CUIRuntime.Of(owner);
            UiBoxDesigner runtimeWindow = runtime?.Window;
            if (runtime != null && (runtime.State == CUIState.Shown || runtime.State == CUIState.Hidden))
            {
                runtime.Rebuild();
            }

            foreach (CuiBinder binder in live.ToArray())
            {
                if (binder.owner == owner && binder.designer != runtimeWindow)
                {
                    binder.RequestRebuild();
                }
            }
        }

        /// <summary>退订 <paramref name="designer"/> 当前的绑定；窗口拆掉之前调用。</summary>
        internal static void Release(UiBoxDesigner designer)
        {
            if (designer == null)
            {
                return;
            }

            CuiBinderHost host = designer.GetComponent<CuiBinderHost>();
            if (host != null)
            {
                host.Replace(null);
            }
        }

        /// <summary>构建完了：应用构建期间记下的显隐，之后的变化立即生效。</summary>
        public void Complete()
        {
            if (deferred == null)
            {
                return;
            }

            List<Action> pending = deferred;
            deferred = null;
            completing = new HashSet<Designer>();
            foreach (Action apply in pending)
            {
                Run(apply);
            }

            // 不等 LateUpdate：调用方接着就按排好的尺寸显示（CUIRuntime.Show、原地重建）。
            foreach (Designer owner in completing)
            {
                Run(() => owner.rowRemakeCheck());
            }

            completing = null;
        }

        /// <summary>现在调一次 <paramref name="apply"/>，之后 <paramref name="source"/> 的 <paramref name="property"/> 每次变化再调。</summary>
        void On(object source, string property, Action apply)
        {
            if (apply == null)
            {
                throw new ArgumentNullException(nameof(apply));
            }

            Run(apply);
            Watch(source, property, apply);
        }

        /// <summary>
        /// 文字块（<c>designer.addP</c> 的返回值）的内容。文字块建的时候文字不能为空（可以是一个空格）：
        /// 原版建空文字的块时不建文字渲染器，之后改什么都显示不出来。
        /// </summary>
        public void Text(FillBlock block, object source, string property, Func<string> get)
        {
            Require(block, get);
            if (block.text_content == null)
            {
                Plugin.Logger.LogWarning(
                    $"[CradleLoader.UI] Text block \"{block.name}\" was created with empty text, so the game gave it no text renderer " +
                    $"and the bound text ({property}) can't be shown. Create it with non-empty text, for example \" \".");
            }

            On(source, property, () =>
            {
                if (block != null)
                {
                    block.Txt(get() ?? "");
                }
            });
        }

        /// <summary>按钮上显示的标题。</summary>
        public void Title(aBtn button, object source, string property, Func<string> get)
        {
            Require(button, get);
            On(source, property, () =>
            {
                if (button != null)
                {
                    button.setSkinTitle(get() ?? "");
                }
            });
        }

        /// <summary>按钮的勾选状态（勾选框、开关一类皮肤）。给了 <paramref name="set"/> 就是双向的：点一下把取反后的值写回去。</summary>
        public void Checked(aBtn button, object source, string property, Func<bool> get, Action<bool> set = null)
        {
            Require(button, get);
            On(source, property, () =>
            {
                if (button != null)
                {
                    button.SetChecked(get());
                }
            });

            if (set != null)
            {
                button.addClickFn(clicked =>
                {
                    // 锁住的按钮有的皮肤点了照样回调（没有点击音效的那些），这里自己挡掉，同原版 fnAutoCheck。
                    if (!disposed && !clicked.isLocked())
                    {
                        // 数据源不发通知时也要把勾画对，写完按读到的值再设一次。
                        Run(() =>
                        {
                            set(!get());
                            clicked.SetChecked(get());
                        });
                    }

                    return true;
                });
            }
        }

        /// <summary>
        /// 鼠标移到按钮上时，在窗口右边的说明浮窗里显示这段文字（和原版设置页的说明框一样，移开后仍显示最后一项）；
        /// 文字为空时收起浮窗。显示中的说明变了会就地更新。
        /// </summary>
        public void Description(aBtn button, object source, string property, Func<string> get)
        {
            Require(button, get);
            descriptionTexts[button] = get;
            button.addHoverFn(hovered =>
            {
                if (!disposed)
                {
                    Run(() => CuiDetailPopup.For(designer)?.Show(designer, hovered, get(), ColorOf(hovered)));
                }

                return true;
            });

            Watch(source, property, () =>
            {
                CuiDetailPopup popup = CuiDetailPopup.Find(designer);
                if (popup != null && popup.Current == button)
                {
                    popup.Refresh(get(), ColorOf(button));
                }
            });
        }

        /// <summary>
        /// 说明文字的颜色（RRGGBBAA 或 Color32，null 用默认色），和 <see cref="Description"/> 配对用：浮窗正显示这个按钮的说明时颜色变了就地更新。
        /// </summary>
        public void DescriptionColor(aBtn button, object source, string property, Func<Color32?> get)
        {
            Require(button, get);
            descriptionColors[button] = get;
            Watch(source, property, () =>
            {
                CuiDetailPopup popup = CuiDetailPopup.Find(designer);
                if (popup != null && popup.Current == button && descriptionTexts.TryGetValue(button, out Func<string> text))
                {
                    popup.Refresh(text(), get());
                }
            });
        }

        /// <summary>按钮能不能点：false 时锁住（变灰，点了没反应），按钮仍留在原位、方向键还能走到。</summary>
        public void Enabled(aBtn button, object source, string property, Func<bool> get)
        {
            Require(button, get);
            On(source, property, () =>
            {
                if (button != null)
                {
                    SetLocked(button, !get());
                }
            });
        }

        /// <summary>
        /// 点击执行 <paramref name="get"/> 取到的命令；<see cref="ICommand.CanExecute"/> 为 false 时按钮锁住，
        /// <see cref="ICommand.CanExecuteChanged"/> 时刷新。<paramref name="source"/> 的 <paramref name="property"/> 换了命令时跟着换；
        /// 命令为 null 时按钮不锁、点了什么都不做。<paramref name="parameter"/> 原样传给命令（列表行一般传这一行的数据项）。
        /// 参数在构建时取一次就定死了；要跟着视图模型属性变的，用下面接 <c>Func&lt;object&gt;</c> 的重载。
        /// </summary>
        public void Command(aBtn button, object source, string property, Func<ICommand> get, object parameter = null)
            => Command(button, source, property, get, () => parameter);

        /// <summary>
        /// 和上面的重载一样，但 <paramref name="parameter"/> 在 CanExecute 和 Execute 时才调用取值，
        /// 所以绑到会变的视图模型属性（如 <c>{Binding SelectedItem}</c>）时，按钮拿到的是当前值。<paramref name="parameter"/> 为 null 或返回 null 时传 null。
        /// </summary>
        public void Command(aBtn button, object source, string property, Func<ICommand> get, Func<object> parameter)
            => BindCommand(button, source, property, get, parameter);

        /// <summary>
        /// 和上面的重载一样，并且 <paramref name="parameterSource"/> 的 <paramref name="parameterProperty"/> 变了（参数绑的视图模型属性，
        /// 如 <c>{Binding SelectedItem}</c>）时重新查 <see cref="ICommand.CanExecute"/>，按钮的锁定状态跟着参数走（和 WPF 一样）。
        /// </summary>
        public void Command(aBtn button, object source, string property, Func<ICommand> get, Func<object> parameter, object parameterSource, string parameterProperty)
        {
            Action refresh = BindCommand(button, source, property, get, parameter);
            Watch(parameterSource, parameterProperty, refresh);
        }

        /// <summary>绑命令，返回按当前命令和参数刷新锁定状态的动作。</summary>
        Action BindCommand(aBtn button, object source, string property, Func<ICommand> get, Func<object> parameter)
        {
            Require(button, get);
            ICommand current = null;
            EventHandler onCanExecuteChanged = null;
            Action refresh = () =>
            {
                if (button != null)
                {
                    SetLocked(button, current != null && !current.CanExecute(parameter?.Invoke()));
                }
            };
            onCanExecuteChanged = (sender, e) =>
            {
                if (!disposed)
                {
                    Run(refresh);
                }
            };

            On(source, property, () =>
            {
                ICommand next = get();
                if (!ReferenceEquals(next, current))
                {
                    if (current != null)
                    {
                        current.CanExecuteChanged -= onCanExecuteChanged;
                    }

                    current = next;
                    if (current != null)
                    {
                        current.CanExecuteChanged += onCanExecuteChanged;
                    }
                }

                refresh();
            });
            releases.Add(() =>
            {
                if (current != null)
                {
                    current.CanExecuteChanged -= onCanExecuteChanged;
                }
            });

            button.addClickFn(clicked =>
            {
                // 锁住的按钮有的皮肤点了照样回调；命令也不一定自己查 CanExecute（WPF 的按钮也是先查再执行）。
                ICommand command = current;
                if (!disposed && command != null && !clicked.isLocked())
                {
                    Run(() =>
                    {
                        object value = parameter?.Invoke();
                        if (command.CanExecute(value))
                        {
                            command.Execute(value);
                        }
                    });
                }

                return true;
            });

            return refresh;
        }

        /// <summary>
        /// 块（文字、按钮、输入框、滑条、图片、按钮组、画布、面板）显示与否。藏起来的块不占位置，同一行后面的块往前挪；
        /// 里面的按钮方向键走不到。滑条连数值框一起藏。
        /// </summary>
        public void Visible(IDesignerBlock block, object source, string property, Func<bool> get)
        {
            Require(block, get);
            Action apply = () =>
            {
                if (designer == null)
                {
                    return;
                }

                Designer owner = CuiBlockVisibility.Set(block, get(), designer);
                if (owner == null)
                {
                    return;
                }

                // 原版 Designer.LateUpdate 按这个标记重排：同一帧里多个块变了（搜索筛选列表）只排一次。
                owner.row_remake_flag = true;
                visibilityOwners.Add(owner);
                completing?.Add(owner);
            };

            if (deferred != null)
            {
                deferred.Add(apply);
            }
            else
            {
                Run(apply);
            }

            Watch(source, property, () =>
            {
                if (deferred != null)
                {
                    // apply 执行时才取值，记一次就够；BuildUI 中途抛异常时 Complete 不会来，不能越攒越多。
                    if (!deferred.Contains(apply))
                    {
                        deferred.Add(apply);
                    }
                }
                else
                {
                    apply();
                }
            });
        }

        /// <summary>搜索栏整行的显隐：标签、输入框、说明文字一起藏、一起现。</summary>
        public void Visible(CuiSearchBar bar, object source, string property, Func<bool> get)
        {
            Require(bar, get);
            Visible(bar.Label, source, property, get);
            Visible(bar.Field, source, property, get);
            Visible(bar.Status, source, property, get);
        }

        /// <summary>滑条的值。给了 <paramref name="set"/> 就是双向的：玩家拖动后写回去。</summary>
        public void Value(aBtnMeter slider, object source, string property, Func<float> get, Action<float> set = null)
        {
            Require(slider, get);
            On(source, property, () =>
            {
                // aBtnMeter.setValue 不触发 changed 回调，不会绕回来。
                if (slider != null && slider.getValue() != get())
                {
                    slider.setValue(get());
                }
            });

            if (set != null)
            {
                slider.addChangedFn((meter, previous, current) =>
                {
                    bool accepted = true;
                    if (!disposed)
                    {
                        Run(() =>
                        {
                            set(current);

                            // 视图模型没照收（钳制、取整）：返回 false 原版不挪滑条，再摆到视图模型的值（它不发通知时也对）。
                            float value = get();
                            if (value != current)
                            {
                                accepted = false;
                                meter.setValue(value);
                            }
                        });
                    }

                    return accepted;
                });
            }
        }

        /// <summary>
        /// 输入框的内容。给了 <paramref name="set"/> 就是双向的：玩家停手 <c>DsnDataInput.changed_delay_maxt</c> 帧（默认 60）
        /// 之后写回去，和原版 fnChangedDelay 的时机一样。视图模型的值没变时不动输入框（玩家打到一半、还没写回去的字不会被冲掉）。
        /// </summary>
        public void Text(LabeledInputField field, object source, string property, Func<string> get, Action<string> set = null)
        {
            Require(field, get);
            string shown = null;
            On(source, property, () =>
            {
                string value = get() ?? "";
                // 比如"所有属性都变了"的通知：这一项的值没变就不动。
                if (value == shown)
                {
                    return;
                }

                shown = value;
                if (field != null && field.text != value)
                {
                    // 程序改的值不必再触发 fnChangedDelay。
                    field.setValue(value, call_changed_delay: false);
                }
            });

            if (set != null)
            {
                field.addChangedDelayFn(changed =>
                {
                    if (!disposed)
                    {
                        Run(() => set(changed.text));
                    }

                    return true;
                });
            }
        }

        /// <summary>单选组选中第几项（从 0 数，-1 表示都没选）。给了 <paramref name="set"/> 就是双向的。</summary>
        public void Selected(BtnContainerRadio<aBtn> radio, object source, string property, Func<int> get, Action<int> set = null)
        {
            Require(radio, get);
            On(source, property, () =>
            {
                if (radio.getValue() != get())
                {
                    radio.setValue(get(), call_bindings: false);
                }
            });

            if (set != null)
            {
                radio.addChangedFn((container, previous, current) =>
                {
                    // 原版的回滚发生在所有回调跑完之后：OnChanged 返回 false 时控件会退回旧选项。
                    // 所以这里不能立刻写 current，要排到下一次派发再写控件的实际值，视图模型和控件才对得上。
                    Infra.CallbackRuntime.Enqueue(() =>
                    {
                        if (!disposed)
                        {
                            Run(() => set(radio.getValue()));
                        }
                    });

                    return true;
                });
            }
        }

        /// <summary>
        /// 列表的数据源：<paramref name="property"/> 换成另一个集合，或者集合发出 <see cref="INotifyCollectionChanged"/>（增删、清空），
        /// 下一帧把整个界面按新数据重建一次；同一帧里多次变化只重建一次。行本身由生成代码在构建时逐项建出来。
        /// </summary>
        public void Items(object source, string property, Func<IEnumerable> get)
        {
            if (get == null)
            {
                throw new ArgumentNullException(nameof(get));
            }

            if (get() is INotifyCollectionChanged collection)
            {
                NotifyCollectionChangedEventHandler onCollectionChanged = (sender, e) => RequestRebuild();
                collection.CollectionChanged += onCollectionChanged;
                releases.Add(() => collection.CollectionChanged -= onCollectionChanged);
            }

            Watch(source, property, RequestRebuild);
        }

        /// <summary>
        /// 下一帧按视图模型现在的状态重建整个界面（重新跑一遍 BuildUI）。窗口在显示时原地刷新，不重开、不重播出现动画；
        /// 由 <see cref="CUIRuntime"/> 管的窗口隐藏着时拆掉，下次显示再建。
        /// </summary>
        public void RequestRebuild()
        {
            if (disposed || rebuildQueued)
            {
                return;
            }

            rebuildQueued = true;
            CuiRebuildQueue.Enqueue(this);
        }

        internal void RebuildNow()
        {
            rebuildQueued = false;
            if (disposed || designer == null)
            {
                return;
            }

            // 窗口里的输入框正在打字（比如搜索框改了查询串、视图模型重新填了列表）：重建会把它连同输入状态一起销毁，
            // 玩家接着打的字就成了操作键。等它失焦（回车、取消、点别处）再重建。
            LabeledInputField typing = LabeledInputField.CurFocused;
            if (typing != null && typing.transform.IsChildOf(designer.transform))
            {
                rebuildQueued = true;
                CuiRebuildQueue.Enqueue(this);
                return;
            }

            CUIRuntime runtime = CUIRuntime.Of(owner);
            if (runtime != null && runtime.Window == designer)
            {
                runtime.Rebuild();
                return;
            }

            // 不归 CUIRuntime 管的窗口（ESC 菜单的分类内容区）：没在显示就不动，宿主下次显示会自己重新 BuildUI。
            if (designer.isActive())
            {
                RebuildInPlace(owner, designer);
            }
        }

        /// <summary>在原窗口里重跑 BuildUI：清空内容再建，窗口尺寸不动。键盘选中的按钮在窗口里时，重建后选中同一位置的按钮。</summary>
        internal static void RebuildInPlace(ICUI owner, UiBoxDesigner designer)
        {
            // 按钮跟着旧内容一起销毁，只能按"窗口里第几个能选的按钮"对回去。
            aBtn selected = aBtn.PreSelected;
            int selectedIndex = selected != null && designer.isContainElement(selected)
                ? CuiBlockVisibility.Selectable(designer).IndexOf(selected)
                : -1;

            designer.Clear();
            designer.init();
            owner.BuildUI(designer);

            // UiBoxDesigner.Clear 会让窗口从零尺寸重新展开一次；原地刷新内容时不要这个动画。
            designer.getBox().wh_animZero(true, true, 1f);

            if (selectedIndex >= 0)
            {
                List<aBtn> buttons = CuiBlockVisibility.Selectable(designer);
                if (buttons.Count != 0)
                {
                    buttons[Math.Min(selectedIndex, buttons.Count - 1)].Select();
                }
            }
        }

        internal void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            live.Remove(this);
            deferred = null;
            foreach (Action release in releases)
            {
                release();
            }

            releases.Clear();
            CuiBlockVisibility.Forget(visibilityOwners);

            // 说明浮窗显示的是这个窗口的按钮时收起来：按钮要么被重建、要么跟窗口一起没了。
            try
            {
                CuiDetailPopup.Find(designer)?.Forget(designer);
            }
            catch (Exception)
            {
                // 窗口正在销毁时找不到窗口族，浮窗会跟着窗口族一起没，不用管。
            }
        }

        void Watch(object source, string property, Action apply)
        {
            if (!(source is INotifyPropertyChanged notifier))
            {
                return;
            }

            PropertyChangedEventHandler onPropertyChanged = (sender, e) =>
            {
                if (!disposed && (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == property))
                {
                    Run(apply);
                }
            };
            notifier.PropertyChanged += onPropertyChanged;
            releases.Add(() => notifier.PropertyChanged -= onPropertyChanged);
        }

        /// <summary>按钮说明的颜色；没绑 DescriptionColor 时为 null（用默认色）。</summary>
        Color32? ColorOf(aBtn button) => descriptionColors.TryGetValue(button, out Func<Color32?> get) ? get() : null;

        static void SetLocked(aBtn button, bool locked)
        {
            if (button.isLocked() != locked)
            {
                // no_change_binding: true 只锁不藏；false 会把按钮 hide() 掉，方向键也走不到。
                button.SetLocked(locked, true, no_change_binding: true);
            }
        }

        static void Run(Action action) => CLAPI.Errors.Guard(action, "updating a CUI binding");

        static void Require(object control, Delegate get)
        {
            if (control == null)
            {
                throw new ArgumentNullException(nameof(control));
            }

            if (get == null)
            {
                throw new ArgumentNullException(nameof(get));
            }
        }
    }

    /// <summary>挂在窗口上，记着它当前生效的绑定；窗口销毁时退订。</summary>
    internal sealed class CuiBinderHost : MonoBehaviour
    {
        CuiBinder binder;

        internal void Replace(CuiBinder next)
        {
            binder?.Dispose();
            binder = next;
        }

        void OnDestroy() => Replace(null);
    }

    /// <summary>攒着等下一帧重建的绑定，在 CUI 根节点的 LateUpdate 里统一处理。</summary>
    internal sealed class CuiRebuildQueue : MonoBehaviour
    {
        static readonly List<CuiBinder> queued = new List<CuiBinder>();
        static CuiRebuildQueue instance;

        internal static void Enqueue(CuiBinder binder)
        {
            queued.Add(binder);
            if (instance == null)
            {
                GameObject root = CUIManager.Root;
                if (root == null)
                {
                    root = new GameObject("CradleLoader.UI.RebuildQueue");
                    DontDestroyOnLoad(root);
                }

                instance = root.GetComponent<CuiRebuildQueue>();
                if (instance == null)
                {
                    instance = root.AddComponent<CuiRebuildQueue>();
                }
            }
        }

        void LateUpdate()
        {
            if (queued.Count == 0)
            {
                return;
            }

            // 重建过程中还可能有新的请求（BuildUI 里改了视图模型），留到下一帧。
            CuiBinder[] batch = queued.ToArray();
            queued.Clear();
            foreach (CuiBinder binder in batch)
            {
                CLAPI.Errors.Guard(binder.RebuildNow, "rebuilding a CUI after its data changed");
            }
        }
    }
}
