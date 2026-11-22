using System;
using System.Collections.Generic;
using Anatomia.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Anatomia.UI
{
    /// <summary>
    /// Base class of a screen controller bound to a UXML tree. Not a MonoBehaviour:
    /// screens are created and owned by <see cref="UIRouter"/>.
    /// Static texts written as "#key" in UXML are localized automatically.
    /// </summary>
    public abstract class UIScreen
    {
        public abstract ScreenId Id { get; }
        public VisualElement Root { get; private set; }
        public bool IsVisible { get; private set; }

        /// <summary>Screens that let the 3D/AR model receive gestures.</summary>
        public virtual bool Uses3DInteraction => false;

        protected AppController App { get; private set; }
        protected UIRouter Router { get; private set; }

        readonly Dictionary<TextElement, string> m_LocalizedTexts = new Dictionary<TextElement, string>();

        public void Attach(VisualElement root, AppController app, UIRouter router)
        {
            Root = root;
            App = app;
            Router = router;
            CollectLocalizedTexts(root);
            OnBind();
            ApplyLocalization();
        }

        public void CollectLocalizedTexts(VisualElement scope)
        {
            scope.Query<TextElement>().ForEach(t =>
            {
                if (!string.IsNullOrEmpty(t.text) && t.text.StartsWith("#", StringComparison.Ordinal))
                    m_LocalizedTexts[t] = t.text.Substring(1);
            });
        }

        public void ApplyLocalization()
        {
            foreach (var kv in m_LocalizedTexts) kv.Key.text = Loc.Get(kv.Value);
            OnLanguageChanged();
        }

        protected abstract void OnBind();
        protected virtual void OnLanguageChanged() { }
        public virtual void OnShow(object args) { }
        public virtual void OnHide() { }
        public virtual void Tick() { }

        /// <summary>Android back / Escape. Return true when handled.</summary>
        public virtual bool OnBack() => false;

        internal void SetVisible(bool visible) => IsVisible = visible;

        // ---------------- Helpers ----------------

        protected T Q<T>(string name) where T : VisualElement
        {
            var e = Root.Q<T>(name);
            if (e == null) Debug.LogError($"[Anatomia] UI element '{name}' ({typeof(T).Name}) missing in screen {Id}.");
            return e;
        }

        protected VisualElement Q(string name) => Q<VisualElement>(name);

        protected Button Btn(string name, Action onClick)
        {
            var b = Q<Button>(name);
            if (b != null && onClick != null) b.clicked += onClick;
            return b;
        }

        protected static void Show(VisualElement e, bool visible)
        {
            if (e != null) e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        protected static void SetText(TextElement e, string text)
        {
            if (e != null) e.text = text;
        }

        protected static void SetFill(VisualElement fill, float ratio)
        {
            if (fill != null) fill.style.width = Length.Percent(Mathf.Clamp01(ratio) * 100f);
        }
    }
}
