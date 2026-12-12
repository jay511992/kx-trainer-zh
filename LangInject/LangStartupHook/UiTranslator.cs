using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using HarmonyLib;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
internal static class UiTranslator
{
	private const string TitleBarSuffix = "-by:卡卡汉化";

	private static int _winFormsPatched;

	private static readonly ConditionalWeakTable<TabControl, object> RegisteredTabControls = new ConditionalWeakTable<TabControl, object>();

	private static readonly ConditionalWeakTable<TabPage, string> EnglishTabTexts = new ConditionalWeakTable<TabPage, string>();

	public static void ApplyWinFormsHooks()
	{
		TryPatchWinForms();
		ScheduleUiRefresh();
	}

	private static void TryPatchWinForms()
	{
		if (_winFormsPatched != 0 || !AppDomain.CurrentDomain.GetAssemblies().Any((Assembly a) => a.GetName().Name == "System.Windows.Forms"))
		{
			return;
		}
		try
		{
			ApplyWinFormsPatches();
			Interlocked.Exchange(ref _winFormsPatched, 1);
		}
		catch
		{
		}
	}

	private static void ScheduleUiRefresh()
	{
		ThreadPool.QueueUserWorkItem(delegate
		{
			for (int i = 0; i < 120; i++)
			{
				Thread.Sleep(250);
				try
				{
					if (Application.OpenForms.Count != 0)
					{
						foreach (Form openForm in Application.OpenForms)
						{
							if (!openForm.IsDisposed && openForm.IsHandleCreated)
							{
								if (openForm.InvokeRequired)
								{
									openForm.BeginInvoke(new Action<Control>(RefreshControlsSafe), openForm);
								}
								else
								{
									RefreshControlsSafe(openForm);
								}
							}
						}
					}
				}
				catch
				{
				}
			}
		});
	}

	private static bool IsWebViewControl(Control? control)
	{
		if (control == null)
		{
			return false;
		}
		string text = ((object)control).GetType().FullName ?? string.Empty;
		if (!text.Contains("WebView2", StringComparison.Ordinal))
		{
			return text.Contains("WebViewHost", StringComparison.Ordinal);
		}
		return true;
	}

	private static void RefreshControlsSafe(Control root)
	{
		try
		{
			RefreshControls(root);
		}
		catch
		{
		}
	}

	private static void RefreshControls(Control root)
	{
		if (root.IsDisposed || IsWebViewControl(root))
		{
			return;
		}
		if (root is TabControl tabControl)
		{
			QueueEnsureTabControlTranslated(tabControl);
		}
		if (root is ListView listView)
		{
			RefreshListViewItems(listView);
		}
		if (root is ComboBox comboBox)
		{
			RefreshComboBoxItems(comboBox);
		}
		RefreshControlText(root);
		foreach (Control control in root.Controls)
		{
			if (!control.IsDisposed && !IsWebViewControl(control))
			{
				RefreshControls(control);
			}
		}
	}

	private static void EnsureTabControlTranslated(TabControl tabControl)
	{
		if (tabControl.IsDisposed || RegisteredTabControls.TryGetValue(tabControl, out object _))
		{
			return;
		}
		RegisteredTabControls.Add(tabControl, null);
		foreach (TabPage tabPage in tabControl.TabPages)
		{
			RefreshTabPageText(tabPage);
		}
		tabControl.ControlAdded += OnTabControlControlAdded;
	}

	private static void OnTabControlControlAdded(object? sender, ControlEventArgs e)
	{
		if (e.Control is TabPage page)
		{
			RefreshTabPageText(page);
		}
	}

	private static void RefreshTabPageText(TabPage page)
	{
		if (!page.IsDisposed)
		{
			string value;
			string text = (EnglishTabTexts.TryGetValue(page, out value) ? value : page.Text);
			if (!string.IsNullOrEmpty(text))
			{
				page.Text = text;
			}
		}
	}

	private static void RememberEnglishTabText(TabPage page, string english)
	{
		EnglishTabTexts.Remove(page);
		EnglishTabTexts.Add(page, english);
	}

	private static void QueueEnsureTabControlTranslated(TabControl tabControl)
	{
		if (tabControl.IsDisposed || !tabControl.IsHandleCreated)
		{
			return;
		}
		if (tabControl.InvokeRequired)
		{
			try
			{
				tabControl.BeginInvoke(new Action<TabControl>(EnsureTabControlTranslated), tabControl);
				return;
			}
			catch
			{
				return;
			}
		}
		EnsureTabControlTranslated(tabControl);
	}

	private static void ScanForTabControls(Control root)
	{
		if (root.IsDisposed || IsWebViewControl(root))
		{
			return;
		}
		if (root is TabControl tabControl)
		{
			QueueEnsureTabControlTranslated(tabControl);
		}
		foreach (Control control in root.Controls)
		{
			if (!IsWebViewControl(control))
			{
				ScanForTabControls(control);
			}
		}
	}

	public static void TabControlOnSelectedIndexChangedPostfix(TabControl __instance)
	{
		if (!__instance.IsDisposed && __instance.SelectedTab != null && !IsWebViewControl(__instance))
		{
			ScanForTabControls(__instance.SelectedTab);
		}
	}

	public static void ControlOnControlAddedPostfix(Control __instance, Control? value)
	{
		if (value != null && !value.IsDisposed && !IsWebViewControl(__instance) && !IsWebViewControl(value))
		{
			if (value is TabControl tabControl)
			{
				QueueEnsureTabControlTranslated(tabControl);
			}
			else if (ContainsTabControl(value))
			{
				ScanForTabControls(value);
			}
		}
	}

	private static bool ContainsTabControl(Control root)
	{
		if (root is TabControl || IsWebViewControl(root))
		{
			return root is TabControl;
		}
		foreach (Control control in root.Controls)
		{
			if (!IsWebViewControl(control) && ContainsTabControl(control))
			{
				return true;
			}
		}
		return false;
	}

	private static bool ShouldAppendTitleBarSuffix(string? text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}

		var trimmed = text.TrimStart();
		return trimmed.StartsWith("KX Trainer Pro", StringComparison.Ordinal)
			|| trimmed.StartsWith("KX 训练器 Pro", StringComparison.Ordinal);
	}

	private static string AppendTitleBarSuffix(string text)
	{
		if (!ShouldAppendTitleBarSuffix(text) || text.EndsWith(TitleBarSuffix, StringComparison.Ordinal))
		{
			return text;
		}

		return text + TitleBarSuffix;
	}

	private static void RefreshControlText(Control control)
	{
		if (control.IsDisposed || IsWebViewControl(control) || control is TabControl)
		{
			return;
		}

		try
		{
			var text = control.Text;
			var translated = TranslationCore.Translate(text);
			if (translated != null && translated != text)
			{
				control.Text = translated;
			}
			else if (control is Form && ShouldAppendTitleBarSuffix(text) && !text.EndsWith(TitleBarSuffix, StringComparison.Ordinal))
			{
				control.Text = text + TitleBarSuffix;
			}

			if (control is TextBox textBox)
			{
				RefreshPlaceholderText(textBox);
			}
		}
		catch
		{
		}
	}

	private static void RefreshPlaceholderText(TextBox textBox)
	{
		try
		{
			var placeholderProp = textBox.GetType().GetProperty("PlaceholderText");
			if (placeholderProp?.GetValue(textBox) is not string placeholder || string.IsNullOrEmpty(placeholder))
			{
				return;
			}

			var translated = TranslationCore.Translate(placeholder);
			if (translated != null && translated != placeholder)
			{
				placeholderProp.SetValue(textBox, translated);
			}
		}
		catch
		{
		}
	}

	private static void RefreshComboBoxItems(ComboBox comboBox)
	{
		for (int i = 0; i < comboBox.Items.Count; i++)
		{
			if (comboBox.Items[i] is string text)
			{
				string text2 = TranslationCore.Translate(text);
				if (text2 != null && text2 != text)
				{
					comboBox.Items[i] = text2;
				}
			}
		}
	}

	private static void RefreshListViewItems(ListView listView)
	{
		foreach (ListViewItem item in listView.Items)
		{
			ApplyToItemText(item);
			for (int i = 0; i < item.SubItems.Count; i++)
			{
				ApplyToSubItemText(item.SubItems[i]);
			}
		}
		foreach (ColumnHeader column in listView.Columns)
		{
			string text = TranslationCore.Translate(column.Text);
			if (text != null && text != column.Text)
			{
				column.Text = text;
			}
		}
	}

	private static void ApplyToItemText(ListViewItem item)
	{
		string text = TranslationCore.Translate(item.Text);
		if (text != null && text != item.Text)
		{
			item.Text = text;
		}
	}

	private static void ApplyToSubItemText(ListViewItem.ListViewSubItem subItem)
	{
		string text = TranslationCore.Translate(subItem.Text);
		if (text != null && text != subItem.Text)
		{
			subItem.Text = text;
		}
	}

	private static void ApplyWinFormsPatches()
	{
		Harmony harmony = new Harmony("kxtrainer.lang.ui");
		PatchTextProperty(harmony, typeof(Control), "TranslateControlTextPrefix");
		PatchTextGetter(harmony, typeof(Control), "ControlTextGetterPostfix");
		PatchPlaceholderText(harmony);
		PatchTextProperty(harmony, typeof(ToolStripItem));
		PatchTextProperty(harmony, typeof(ListViewItem));
		PatchTextProperty(harmony, typeof(ColumnHeader));
		PatchTextProperty(harmony, typeof(DataGridViewColumn));
		Type nestedType = typeof(ListViewItem).GetNestedType("ListViewSubItem", BindingFlags.Public);
		if (nestedType != null)
		{
			PatchTextProperty(harmony, nestedType);
		}
		PatchListViewItemConstructors(harmony);
		PatchSubItemsAdd(harmony);
		PatchMessageBox(harmony);
		PatchComboBox(harmony);
		PatchTabControl(harmony);
	}

	private static void PatchTabControl(Harmony harmony)
	{
		MethodInfo methodInfo = AccessTools.Method(typeof(TabControl), "OnSelectedIndexChanged", new Type[1] { typeof(EventArgs) });
		if (methodInfo != null)
		{
			harmony.Patch(methodInfo, null, new HarmonyMethod(typeof(UiTranslator), "TabControlOnSelectedIndexChangedPostfix"));
		}
		MethodInfo methodInfo2 = AccessTools.Method(typeof(Control), "OnControlAdded", new Type[1] { typeof(Control) });
		if (methodInfo2 != null)
		{
			harmony.Patch(methodInfo2, null, new HarmonyMethod(typeof(UiTranslator), "ControlOnControlAddedPostfix"));
		}
		MethodInfo methodInfo3 = AccessTools.Method(typeof(Control), "OnHandleCreated", Type.EmptyTypes);
		if (methodInfo3 != null)
		{
			harmony.Patch(methodInfo3, null, new HarmonyMethod(typeof(UiTranslator), "ControlOnHandleCreatedPostfix"));
		}
	}

	public static void ControlOnHandleCreatedPostfix(Control __instance)
	{
		if (!IsWebViewControl(__instance) && __instance is TabControl tabControl)
		{
			QueueEnsureTabControlTranslated(tabControl);
		}
	}

	private static void PatchMessageBox(Harmony harmony)
	{
		PatchShowOverload(harmony, new Type[1] { typeof(string) }, "MessageBoxTextOnlyPrefix");
		PatchShowOverload(harmony, new Type[2]
		{
			typeof(string),
			typeof(string)
		}, "MessageBoxTextCaptionPrefix");
		PatchShowOverload(harmony, new Type[3]
		{
			typeof(string),
			typeof(string),
			typeof(MessageBoxButtons)
		}, "MessageBoxTextCaptionPrefix");
		PatchShowOverload(harmony, new Type[4]
		{
			typeof(string),
			typeof(string),
			typeof(MessageBoxButtons),
			typeof(MessageBoxIcon)
		}, "MessageBoxTextCaptionPrefix");
		PatchShowOverload(harmony, new Type[5]
		{
			typeof(string),
			typeof(string),
			typeof(MessageBoxButtons),
			typeof(MessageBoxIcon),
			typeof(MessageBoxDefaultButton)
		}, "MessageBoxTextCaptionPrefix");
		PatchShowOverload(harmony, new Type[6]
		{
			typeof(string),
			typeof(string),
			typeof(MessageBoxButtons),
			typeof(MessageBoxIcon),
			typeof(MessageBoxDefaultButton),
			typeof(MessageBoxOptions)
		}, "MessageBoxTextCaptionPrefix");
		PatchShowOverload(harmony, new Type[3]
		{
			typeof(IWin32Window),
			typeof(string),
			typeof(string)
		}, "MessageBoxOwnerTextCaptionPrefix");
		PatchShowOverload(harmony, new Type[5]
		{
			typeof(IWin32Window),
			typeof(string),
			typeof(string),
			typeof(MessageBoxButtons),
			typeof(MessageBoxIcon)
		}, "MessageBoxOwnerTextCaptionPrefix");
		PatchShowOverload(harmony, new Type[6]
		{
			typeof(IWin32Window),
			typeof(string),
			typeof(string),
			typeof(MessageBoxButtons),
			typeof(MessageBoxIcon),
			typeof(MessageBoxDefaultButton)
		}, "MessageBoxOwnerTextCaptionPrefix");
		PatchShowOverload(harmony, new Type[7]
		{
			typeof(IWin32Window),
			typeof(string),
			typeof(string),
			typeof(MessageBoxButtons),
			typeof(MessageBoxIcon),
			typeof(MessageBoxDefaultButton),
			typeof(MessageBoxOptions)
		}, "MessageBoxOwnerTextCaptionPrefix");
	}

	private static void PatchShowOverload(Harmony harmony, Type[] signature, string prefixName)
	{
		try
		{
			MethodInfo methodInfo = AccessTools.Method(typeof(MessageBox), "Show", signature);
			if (!(methodInfo == null))
			{
				harmony.Patch(methodInfo, new HarmonyMethod(typeof(UiTranslator), prefixName));
			}
		}
		catch
		{
		}
	}

	public static void MessageBoxTextOnlyPrefix(ref string text)
	{
		TranslatePrefix(ref text);
	}

	public static void MessageBoxTextCaptionPrefix(ref string text, ref string caption)
	{
		TranslatePrefix(ref text);
		TranslatePrefix(ref caption);
	}

	public static void MessageBoxOwnerTextCaptionPrefix(IWin32Window owner, ref string text, ref string caption)
	{
		TranslatePrefix(ref text);
		TranslatePrefix(ref caption);
	}

	private static void PatchComboBox(Harmony harmony)
	{
		Type typeFromHandle = typeof(ComboBox.ObjectCollection);
		MethodInfo method = AccessTools.Method(typeof(UiTranslator), "TranslateObjectPrefix");
		MethodInfo method2 = AccessTools.Method(typeof(UiTranslator), "TranslateObjectArrayPrefix");
		MethodInfo methodInfo = AccessTools.Method(typeFromHandle, "Add", new Type[1] { typeof(object) });
		if (methodInfo != null)
		{
			harmony.Patch(methodInfo, new HarmonyMethod(method));
		}
		MethodInfo methodInfo2 = AccessTools.Method(typeFromHandle, "AddRange", new Type[1] { typeof(object[]) });
		if (methodInfo2 != null)
		{
			harmony.Patch(methodInfo2, new HarmonyMethod(method2));
		}
		MethodInfo methodInfo3 = AccessTools.Method(typeFromHandle, "AddRange", new Type[1] { typeof(IEnumerable) });
		if (methodInfo3 != null)
		{
			harmony.Patch(methodInfo3, null, new HarmonyMethod(typeof(UiTranslator), "ComboAddRangePostfix"));
		}
		MethodInfo methodInfo4 = AccessTools.Method(typeFromHandle, "Insert", new Type[2]
		{
			typeof(int),
			typeof(object)
		});
		if (methodInfo4 != null)
		{
			harmony.Patch(methodInfo4, new HarmonyMethod(typeof(UiTranslator), "TranslateInsertPrefix"));
		}
	}

	public static void TranslateInsertPrefix(int index, ref object item)
	{
		TranslateObjectPrefix(ref item);
	}

	public static void TranslateObjectPrefix(ref object item)
	{
		if (item is string text)
		{
			string text2 = TranslationCore.Translate(text);
			if (text2 != null)
			{
				item = text2;
			}
		}
	}

	public static void TranslateObjectArrayPrefix(ref object[]? items)
	{
		if (items == null)
		{
			return;
		}
		for (int i = 0; i < items.Length; i++)
		{
			if (items[i] is string text)
			{
				string text2 = TranslationCore.Translate(text);
				if (text2 != null)
				{
					items[i] = text2;
				}
			}
		}
	}

	public static void ComboAddRangePostfix(ComboBox.ObjectCollection __instance)
	{
		for (int i = 0; i < __instance.Count; i++)
		{
			if (__instance[i] is string text)
			{
				string text2 = TranslationCore.Translate(text);
				if (text2 != null && text2 != text)
				{
					__instance[i] = text2;
				}
			}
		}
	}

	private static void PatchListViewItemConstructors(Harmony harmony)
	{
		MethodInfo method = AccessTools.Method(typeof(UiTranslator), "TranslateStringArrayPrefix");
		foreach (ConstructorInfo declaredConstructor in AccessTools.GetDeclaredConstructors(typeof(ListViewItem), null))
		{
			ParameterInfo[] parameters = declaredConstructor.GetParameters();
			if (parameters.Length == 1 && parameters[0].ParameterType == typeof(string[]))
			{
				harmony.Patch(declaredConstructor, new HarmonyMethod(method));
			}
		}
	}

	private static void PatchSubItemsAdd(Harmony harmony)
	{
		MethodInfo methodInfo = AccessTools.Method(typeof(ListViewItem.ListViewSubItemCollection), "Add", new Type[1] { typeof(string) });
		if (!(methodInfo == null))
		{
			MethodInfo method = AccessTools.Method(typeof(UiTranslator), "TranslatePrefix");
			harmony.Patch(methodInfo, new HarmonyMethod(method));
		}
	}

	private static void PatchTextProperty(Harmony harmony, Type type, string prefixName = "TranslatePrefix")
	{
		MethodInfo methodInfo = AccessTools.PropertySetter(type, "Text");
		if (!(methodInfo == null))
		{
			MethodInfo method = AccessTools.Method(typeof(UiTranslator), prefixName);
			harmony.Patch(methodInfo, new HarmonyMethod(method));
		}
	}

	private static void PatchPlaceholderText(Harmony harmony)
	{
		var placeholderProp = typeof(TextBox).GetProperty("PlaceholderText");
		var setter = placeholderProp?.GetSetMethod();
		if (setter == null)
		{
			return;
		}

		harmony.Patch(setter, new HarmonyMethod(typeof(UiTranslator), nameof(TranslatePrefix)));
	}

	private static void PatchTextGetter(Harmony harmony, Type type, string postfixName)
	{
		MethodInfo methodInfo = AccessTools.PropertyGetter(type, "Text");
		if (!(methodInfo == null))
		{
			harmony.Patch(methodInfo, null, new HarmonyMethod(typeof(UiTranslator), postfixName));
		}
	}

	public static void TranslateStringArrayPrefix(ref string[]? items)
	{
		if (items == null)
		{
			return;
		}
		for (int i = 0; i < items.Length; i++)
		{
			string text = TranslationCore.Translate(items[i]);
			if (text != null)
			{
				items[i] = text;
			}
		}
	}

	public static void TranslatePrefix(ref string value)
	{
		string text = TranslationCore.Translate(value);
		if (text != null)
		{
			value = text;
		}
	}

	public static void TranslateControlTextPrefix(ref string value, Control __instance)
	{
		if (IsWebViewControl(__instance) || __instance is TabControl)
		{
			return;
		}
		if (__instance is Form)
		{
			TranslatePrefix(ref value);
			value = AppendTitleBarSuffix(value);
			return;
		}
		if (__instance is TabPage page)
		{
			if (!string.IsNullOrEmpty(value))
			{
				RememberEnglishTabText(page, value);
				string text = TranslationCore.Translate(value);
				if (text != null)
				{
					value = text;
				}
			}
		}
		else
		{
			TranslatePrefix(ref value);
		}
	}

	public static void ControlTextGetterPostfix(Control __instance, ref string __result)
	{
		if (IsWebViewControl(__instance) || __instance is TabControl)
		{
			return;
		}

		if (__instance is Form)
		{
			var formTitle = TranslationCore.Translate(__result);
			if (formTitle != null)
			{
				__result = formTitle;
			}

			__result = AppendTitleBarSuffix(__result);
			return;
		}

		if (__instance is TabPage key && EnglishTabTexts.TryGetValue(key, out string value))
		{
			__result = value;
			return;
		}

		var translated = TranslationCore.Translate(__result);
		if (translated != null)
		{
			__result = translated;
		}
	}
}
