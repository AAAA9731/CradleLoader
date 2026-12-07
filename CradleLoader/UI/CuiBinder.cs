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
    /// Data binding for one build: connects view model properties to the controls built by <see cref="ICUI.BuildUI"/> so controls follow property changes;
    /// checkboxes, sliders, input fields and radio groups are two-way and write the player's changes back to the view model. Generated code calls <see cref="Begin"/> at the start of BuildUI and <see cref="Complete"/> at the end.
    /// When the same window is built again or destroyed, all bindings of the previous build are unsubscribed.
    /// </summary>
    /// <remarks>
    /// Only a source implementing <see cref="INotifyPropertyChanged"/> is followed; other objects are read once at build time. Notifications must be raised on the main thread.
    /// A notification with a null or empty property name means "all properties changed".
    /// </remarks>
    public sealed class CuiBinder
    {
        readonly ICUI owner;
        readonly UiBoxDesigner designer;
        readonly List<Action> releases = new List<Action>();

        // Description popup text and color are stored per button: DescriptionColor may be bound after Description, so hover and changes each look them up by button.
        readonly Dictionary<aBtn, Func<string>> descriptionTexts = new Dictionary<aBtn, Func<string>>();
        readonly Dictionary<aBtn, Func<Color32?>> descriptionColors = new Dictionary<aBtn, Func<Color32?>>();

        // During the build the blocks are not all placed, so rows cannot be relaid out; visibility is recorded and applied together in Complete. null means already completed.
        List<Action> deferred = new List<Action>();

        // Panels whose visibility changed while Complete applies it, relaid out right after; null outside Complete.
        HashSet<Designer> completing;

        // Panels whose visibility was changed; handed back to CuiBlockVisibility on unsubscribe.
        readonly HashSet<Designer> visibilityOwners = new HashSet<Designer>();

        bool disposed;
        bool rebuildQueued;

        // Active bindings: when the whole view model is replaced (RebuildFor), content built from the same CUI everywhere must be found, including windows CUIRuntime does not manage such as ESC menu categories.
        static readonly List<CuiBinder> live = new List<CuiBinder>();

        CuiBinder(ICUI owner, UiBoxDesigner designer)
        {
            this.owner = owner;
            this.designer = designer;
        }

        /// <summary>Starts a build of <paramref name="designer"/>: unsubscribes its previous build's bindings and returns this one's.</summary>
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
        /// Called after the view model is replaced with another object (the generated ViewModel setter calls it): windows managed by <see cref="CUIRuntime"/> behave like <see cref="CUIRuntime.Rebuild"/>
        /// (refresh in place if shown, torn down if hidden); content built elsewhere from this CUI (the ESC menu category content area) is rebuilt next frame with the new view model instead of staying bound to the old one.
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

        /// <summary>Unsubscribes the current bindings of <paramref name="designer"/>; call before the window is torn down.</summary>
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

        /// <summary>The build is done: applies the visibility recorded during the build; later changes take effect immediately.</summary>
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

            // Do not wait for LateUpdate: the caller shows the window right away at the laid-out size (CUIRuntime.Show, in-place rebuild).
            foreach (Designer owner in completing)
            {
                Run(() => owner.rowRemakeCheck());
            }

            completing = null;
        }

        /// <summary>Calls <paramref name="apply"/> now, then again whenever <paramref name="property"/> of <paramref name="source"/> changes.</summary>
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
        /// Content of a text block (returned by <c>designer.addP</c>). The text must not be empty when the block is created (a single space works):
        /// the game creates no text renderer for a block with empty text, so later changes never show.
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

        /// <summary>The title shown on the button.</summary>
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

        /// <summary>The button's checked state (checkbox, toggle and similar skins). With <paramref name="set"/> it is two-way: a click writes back the toggled value.</summary>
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
                    // Some skins still fire the callback when a locked button is clicked (those without a click sound); block it here, as the game's fnAutoCheck does.
                    if (!disposed && !clicked.isLocked())
                    {
                        // Even if the source sends no notification, the check mark must be right: after writing, set it again from the value read back.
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
        /// When the mouse is over the button, shows this text in the description popup to the right of the window (like the game's settings page description box; the last item stays shown after moving away);
        /// empty text hides the popup. A change to the description being shown updates in place.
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
        /// Color of the description text (RRGGBBAA or Color32; null uses the default color), paired with <see cref="Description"/>: if the color changes while the popup shows this button's description, it updates in place.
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

        /// <summary>Whether the button can be clicked: false locks it (grayed out, clicks do nothing); the button stays in place and arrow keys can still reach it.</summary>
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
        /// A click executes the command returned by <paramref name="get"/>; the button is locked while <see cref="ICommand.CanExecute"/> is false
        /// and refreshed on <see cref="ICommand.CanExecuteChanged"/>. When <paramref name="property"/> of <paramref name="source"/> switches to another command, the button follows;
        /// a null command leaves the button unlocked and a click does nothing. <paramref name="parameter"/> is passed to the command unchanged (list rows usually pass the row's data item).
        /// The parameter is read once at build time and then fixed; for one that follows a view model property, use the overload below taking <c>Func&lt;object&gt;</c>.
        /// </summary>
        public void Command(aBtn button, object source, string property, Func<ICommand> get, object parameter = null)
            => Command(button, source, property, get, () => parameter);

        /// <summary>
        /// Same as the overload above, but <paramref name="parameter"/> is called for its value only at CanExecute and Execute time,
        /// so when bound to a changing view model property (such as <c>{Binding SelectedItem}</c>) the button gets the current value. A null <paramref name="parameter"/> or a null return passes null.
        /// </summary>
        public void Command(aBtn button, object source, string property, Func<ICommand> get, Func<object> parameter)
            => BindCommand(button, source, property, get, parameter);

        /// <summary>
        /// Same as the overload above, and also re-queries <see cref="ICommand.CanExecute"/> when <paramref name="parameterProperty"/> of <paramref name="parameterSource"/> changes (the view model property the parameter is bound to,
        /// such as <c>{Binding SelectedItem}</c>), so the button's locked state follows the parameter (as in WPF).
        /// </summary>
        public void Command(aBtn button, object source, string property, Func<ICommand> get, Func<object> parameter, object parameterSource, string parameterProperty)
        {
            Action refresh = BindCommand(button, source, property, get, parameter);
            Watch(parameterSource, parameterProperty, refresh);
        }

        /// <summary>Binds a command; returns an action that refreshes the locked state from the current command and parameter.</summary>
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
                // Some skins still fire the callback on a locked button, and a command does not necessarily check CanExecute itself (WPF buttons also check before executing).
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
        /// Whether a block (text, button, input field, slider, image, button group, canvas, panel) is shown. A hidden block takes no space and later blocks in the same row move up;
        /// arrow keys cannot reach the buttons inside. A slider is hidden together with its value box.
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

                // The game's Designer.LateUpdate relays out by this flag: several blocks changing in one frame (search filtering a list) relay out only once.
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
                    // apply reads its value only when run, so recording it once is enough; if BuildUI throws partway Complete never comes, so it must not pile up.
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

        /// <summary>Visibility of a whole search bar row: the label, input field and description text hide and show together.</summary>
        public void Visible(CuiSearchBar bar, object source, string property, Func<bool> get)
        {
            Require(bar, get);
            Visible(bar.Label, source, property, get);
            Visible(bar.Field, source, property, get);
            Visible(bar.Status, source, property, get);
        }

        /// <summary>The slider value. With <paramref name="set"/> it is two-way: written back after the player drags.</summary>
        public void Value(aBtnMeter slider, object source, string property, Func<float> get, Action<float> set = null)
        {
            Require(slider, get);
            On(source, property, () =>
            {
                // aBtnMeter.setValue does not fire the changed callback, so it does not loop back.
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

                            // The view model did not take the value as is (clamped, rounded): return false so the game does not move the slider, then set it to the view model's value (correct even if it sends no notification).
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
        /// Content of an input field. With <paramref name="set"/> it is two-way: written back after the player pauses for <c>DsnDataInput.changed_delay_maxt</c> frames (default 60),
        /// the same timing as the game's fnChangedDelay. The input field is left alone when the view model value did not change (half-typed text not yet written back is not overwritten).
        /// </summary>
        public void Text(LabeledInputField field, object source, string property, Func<string> get, Action<string> set = null)
        {
            Require(field, get);
            string shown = null;
            On(source, property, () =>
            {
                string value = get() ?? "";
                // For example an "all properties changed" notification: if this item's value did not change, leave it.
                if (value == shown)
                {
                    return;
                }

                shown = value;
                if (field != null && field.text != value)
                {
                    // Values set by code need not fire fnChangedDelay again.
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

        /// <summary>Index of the selected item in a radio group (from 0; -1 means none). With <paramref name="set"/> it is two-way.</summary>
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
                    // The game rolls back after all callbacks have run: when OnChanged returns false the control reverts to the old option.
                    // So current cannot be written right away; the control's actual value is written on the next dispatch so the view model and control agree.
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
        /// The list's data source: when <paramref name="property"/> switches to another collection, or the collection raises <see cref="INotifyCollectionChanged"/> (add, remove, clear),
        /// the whole UI is rebuilt from the new data next frame; several changes in one frame rebuild only once. Rows themselves are built item by item by generated code at build time.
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
        /// Rebuilds the whole UI next frame from the view model's current state (runs BuildUI again). A shown window refreshes in place, not reopened, no appear animation replayed;
        /// a hidden window managed by <see cref="CUIRuntime"/> is torn down and rebuilt on the next show.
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

            // An input field in the window is being typed into (for example the search box changed the query and the view model refilled the list): rebuilding would destroy it with its input state,
            // and the player's further keystrokes would become commands. Rebuild once it loses focus (Enter, cancel, clicking elsewhere).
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

            // Windows not managed by CUIRuntime (the ESC menu category content area): leave them if not shown; the host runs BuildUI again the next time it shows.
            if (designer.isActive())
            {
                RebuildInPlace(owner, designer);
            }
        }

        /// <summary>Reruns BuildUI in the same window: clears the content and builds again, keeping the window size. If the keyboard-selected button is in the window, the button at the same position is selected after the rebuild.</summary>
        internal static void RebuildInPlace(ICUI owner, UiBoxDesigner designer)
        {
            // Buttons are destroyed with the old content, so they can only be matched back by "the Nth selectable button in the window".
            aBtn selected = aBtn.PreSelected;
            int selectedIndex = selected != null && designer.isContainElement(selected)
                ? CuiBlockVisibility.Selectable(designer).IndexOf(selected)
                : -1;

            designer.Clear();
            designer.init();
            owner.BuildUI(designer);

            // UiBoxDesigner.Clear makes the window expand again from zero size; an in-place content refresh does not want that animation.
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

            // If the description popup is showing a button of this window, hide it: the button is either rebuilt or gone with the window.
            try
            {
                CuiDetailPopup.Find(designer)?.Forget(designer);
            }
            catch (Exception)
            {
                // While the window is being destroyed its family cannot be found; the popup goes away with the family, nothing to do.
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

        /// <summary>The button's description color; null (default color) when DescriptionColor is not bound.</summary>
        Color32? ColorOf(aBtn button) => descriptionColors.TryGetValue(button, out Func<Color32?> get) ? get() : null;

        static void SetLocked(aBtn button, bool locked)
        {
            if (button.isLocked() != locked)
            {
                // no_change_binding: true only locks without hiding; false would hide() the button so arrow keys cannot reach it.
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

    /// <summary>Attached to a window; holds its currently active bindings and unsubscribes them when the window is destroyed.</summary>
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

    /// <summary>Bindings waiting to be rebuilt next frame, processed together in the CUI root's LateUpdate.</summary>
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

            // New requests may arrive during rebuilding (BuildUI changed the view model); they wait for the next frame.
            CuiBinder[] batch = queued.ToArray();
            queued.Clear();
            foreach (CuiBinder binder in batch)
            {
                CLAPI.Errors.Guard(binder.RebuildNow, "rebuilding a CUI after its data changed");
            }
        }
    }
}
