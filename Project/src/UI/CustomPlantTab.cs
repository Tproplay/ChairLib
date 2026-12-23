using System;
using System.Collections.Generic;
using ChairLib.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace ChairLib.UI;

/// <summary>
/// Builds and manages the custom "ChairLib" plant picker tab inside both the standard
/// <see cref="SeedLibrary"/> and I, Zombie <see cref="IZBottomMenu"/> plant libraries.
/// Uses the cloned <see cref="UIButton"/> directly (no custom IL2CPP MonoBehaviour injection)
/// and cached reflection for TextMeshPro labels (no hard <c>Unity.TextMeshPro</c> reference).
/// </summary>
internal static class CustomPlantTab
{
    private const string TabButtonName = "ChairLib_CustomTab";
    private const string TabPageName = "ChairLib_CustomCards";
    private const string TabLabel = "ChairLib";
    private const int PageCardMax = 54;

    private static GameObject? _customButton;
    private static GameObject? _customPage;
    private static Transform? _buttonBar;
    private static Transform? _pagesContainer;
    private static bool _isIzMode;
    private static bool _pageBuilt;

    internal static bool IsPageOpen => _customPage != null && _customPage.activeSelf;

    internal static bool IsChairLibCard(CardUI? card)
        => card != null && _customPage != null && card.transform.IsChildOf(_customPage.transform);

    internal static bool IsCustomButton(GameObject? target)
        => target != null && _customButton != null && target == _customButton;

    internal static bool IsSiblingTabButton(GameObject? target)
    {
        if (target == null || _buttonBar == null || target == _customButton)
            return false;

        return target.transform.IsChildOf(_buttonBar);
    }

    internal static void ClosePage()
    {
        if (_customPage != null)
            _customPage.SetActive(false);
    }

    internal static void EnsureButton()
    {
        try
        {
            var board = Board.Instance;
            if (board == null || Core.Plants.All.Count == 0)
                return;

            bool isIz = board.boardTag.isIZ;
            Transform? buttonBar;
            Transform? templateButton;
            Transform? pagesContainer;

            if (isIz)
            {
                var izLibrary = IZBottomMenu.Instance?.plantLibrary;
                if (izLibrary == null) return;
                buttonBar = izLibrary.transform.FindChild("Buttons");
                templateButton = buttonBar?.FindChild("NextPage");
                pagesContainer = izLibrary.transform.FindChild("Grid");
            }
            else
            {
                var ui = InGameUI.Instance;
                if (ui == null) return;
                buttonBar = ui.transform.FindChild("Bottom/SeedLibrary/ShowCardLayout");
                templateButton = buttonBar?.FindChild("ColorCards");
                pagesContainer = ui.transform.FindChild("Bottom/SeedLibrary/Grid/CardPagesContainer");
            }

            if (buttonBar == null || templateButton == null || pagesContainer == null)
                return;

            // Idempotent guard: reuse existing button if already mounted on this board.
            var existing = buttonBar.FindChild(TabButtonName);
            if (existing != null)
            {
                _customButton = existing.gameObject;
                _buttonBar = buttonBar;
                _pagesContainer = pagesContainer;
                _isIzMode = isIz;
                return;
            }

            // New board / UI hierarchy: discard stale cached page state.
            _customPage = null;
            _pageBuilt = false;
            _buttonBar = buttonBar;
            _pagesContainer = pagesContainer;
            _isIzMode = isIz;

            var buttonObj = UnityEngine.Object.Instantiate(templateButton.gameObject, buttonBar);
            buttonObj.name = TabButtonName;
            buttonObj.SetActive(true);

            UiReflection.TrySetTmpText(buttonObj, TabLabel);

            _customButton = buttonObj;
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to initialize ChairLib plant tab button: {ex.Message}");
        }
    }

    internal static void OpenPage()
    {
        try
        {
            if (Board.Instance == null || _pagesContainer == null)
                return;

            HideAllPages(_pagesContainer);

            if (_pageBuilt && _customPage != null)
            {
                _customPage.SetActive(true);
                return;
            }

            var plants = CollectChairLibPlants();
            if (plants.Count == 0)
            {
                ChairLog.Warn($"ChairLib tab has 0 plants to display (registered={Core.Plants.All.Count}).");
                return;
            }

            bool built = _isIzMode ? BuildIzPage(plants) : BuildStandardPage(plants);
            if (!built) return;

            _pageBuilt = true;
            ChairLog.Info($"Opened ChairLib tab ({(_isIzMode ? "IZ" : "Standard")}) with {plants.Count} plant(s).");
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to open ChairLib plant tab: {ex.Message}");
        }
    }

    private static List<PlantType> CollectChairLibPlants()
    {
        var list = new List<PlantType>();
        var rm = GameAPP.resourcesManager;
        if (rm?.plantPreviews == null)
            return list;

        foreach (var def in Core.Plants.All)
        {
            var pt = (PlantType)def.AssignedId;
            if (!rm.plantPreviews.TryGetValue(pt, out var preview) || preview == null)
                continue;
            list.Add(pt);
        }

        list.Sort((a, b) => ((int)a).CompareTo((int)b));
        return list;
    }

    private static bool BuildStandardPage(List<PlantType> plants)
    {
        var templatePage = FindPageWithCardTemplate(_pagesContainer!, "ColorCards");
        if (templatePage == null || templatePage.childCount == 0)
        {
            ChairLog.Warn($"Cannot build standard ChairLib page: no page with CardUI found (children={_pagesContainer!.childCount}).");
            return false;
        }

        var pageObj = UnityEngine.Object.Instantiate(templatePage.gameObject, _pagesContainer);
        pageObj.name = TabPageName;
        pageObj.SetActive(true);
        _customPage = pageObj;

        int pageCount = (plants.Count + PageCardMax - 1) / PageCardMax;
        for (int i = pageObj.transform.childCount - 1; i >= 1; i--)
            UnityEngine.Object.Destroy(pageObj.transform.GetChild(i).gameObject);

        var firstGrid = pageObj.transform.GetChild(0);
        if (firstGrid.childCount == 0)
        {
            ChairLog.Warn($"Cannot build standard ChairLib page: grid '{firstGrid.name}' has no card template.");
            return false;
        }

        firstGrid.gameObject.SetActive(true);
        for (int i = firstGrid.childCount - 1; i >= 1; i--)
            UnityEngine.Object.Destroy(firstGrid.GetChild(i).gameObject);

        var cardTemplate = firstGrid.GetChild(0).gameObject;
        firstGrid.gameObject.name = "SampleGrid_1";

        for (int p = 1; p < pageCount; p++)
        {
            var extraGrid = UnityEngine.Object.Instantiate(firstGrid.gameObject, pageObj.transform);
            extraGrid.name = $"SampleGrid_{p + 1}";
        }

        var rm = GameAPP.resourcesManager;
        int index = 0;

        for (int p = 0; p < pageCount && index < plants.Count; p++)
        {
            var grid = pageObj.transform.GetChild(p);
            for (int slot = 0; slot < PageCardMax && index < plants.Count; slot++)
            {
                var pt = plants[index++];
                var cardObj = UnityEngine.Object.Instantiate(cardTemplate, grid);
                cardObj.name = pt.ToString();
                cardObj.SetActive(true);

                var cardUI = cardObj.transform.GetChild(1).GetComponent<CardUI>();
                var shadowTransform = cardObj.transform.GetChild(0);
                shadowTransform.localPosition = cardUI.transform.localPosition;
                shadowTransform.localRotation = cardUI.transform.localRotation;
                shadowTransform.localScale = cardUI.transform.localScale;

                Mouse.Instance?.ChangeCardSprite(pt, cardUI);

                var sprite = GetPreviewSprite(rm, pt);
                var cardImg = cardUI.transform.GetChild(0).GetComponent<Image>();
                if (cardImg != null && sprite != null)
                {
                    cardImg.sprite = sprite;
                    var shadowImg = shadowTransform.GetChild(0).GetComponent<Image>();
                    if (shadowImg != null)
                        shadowImg.sprite = sprite;

                    var shadowRect = shadowTransform.GetChild(0).GetComponent<RectTransform>();
                    var cardRect = cardUI.transform.GetChild(0).GetComponent<RectTransform>();
                    if (shadowRect != null && cardRect != null)
                        shadowRect.sizeDelta = cardRect.sizeDelta;
                }

                GetPlantCostAndCooldown(pt, out int cost, out float cd);
                string costText = cost.ToString();
                UiReflection.TrySetTmpText(cardUI.transform.GetChild(1).gameObject, costText);
                UiReflection.TrySetTmpText(shadowTransform.GetChild(1).gameObject, costText);

                UiReflection.TryEnableCollider(cardUI.gameObject);

                cardUI.thePlantType = pt;
                cardUI.theSeedType = (int)pt;
                cardUI.theSeedCost = cost;
                cardUI.fullCD = cd;
                cardUI.CD = cd;
                cardUI.isAvailable = true;
                cardUI.disabled = false;
                cardUI.isSelected = false;
                cardUI.isPickUp = false;
                cardUI.board = Board.Instance;
            }
        }

        UnityEngine.Object.Destroy(cardTemplate);
        return true;
    }

    private static bool BuildIzPage(List<PlantType> plants)
    {
        var templatePage = FindPageWithCardTemplate(_pagesContainer!, "全部植物");
        if (templatePage == null)
        {
            var names = new List<string>();
            for (int i = 0; i < _pagesContainer!.childCount; i++)
            {
                var c = _pagesContainer.GetChild(i);
                var card = c.GetComponentInChildren<CardUI>(true);
                names.Add($"{c.name}(children={c.childCount},hasCard={card != null})");
            }
            ChairLog.Warn($"Cannot build IZ ChairLib page: no page with CardUI found. Pages: [{string.Join(", ", names)}]");
            return false;
        }

        // Find the first grid child inside templatePage that actually contains a CardUI.
        Transform? templateGrid = null;
        for (int i = 0; i < templatePage.childCount; i++)
        {
            var g = templatePage.GetChild(i);
            if (g.childCount > 0 && g.GetComponentInChildren<CardUI>(true) != null)
            {
                templateGrid = g;
                break;
            }
        }

        if (templateGrid == null)
        {
            ChairLog.Warn($"Cannot build IZ ChairLib page: page '{templatePage.name}' has no non-empty grid with CardUI.");
            return false;
        }

        int gridIndex = templateGrid.GetSiblingIndex();
        var pageObj = UnityEngine.Object.Instantiate(templatePage.gameObject, _pagesContainer);
        pageObj.name = TabPageName;
        pageObj.SetActive(true);
        _customPage = pageObj;

        var firstGrid = pageObj.transform.GetChild(gridIndex);
        for (int i = pageObj.transform.childCount - 1; i >= 0; i--)
        {
            if (i != gridIndex)
                UnityEngine.Object.Destroy(pageObj.transform.GetChild(i).gameObject);
        }

        firstGrid.gameObject.SetActive(true);
        for (int i = firstGrid.childCount - 1; i >= 1; i--)
            UnityEngine.Object.Destroy(firstGrid.GetChild(i).gameObject);

        var cardTemplate = firstGrid.GetChild(0).gameObject;
        firstGrid.gameObject.name = "PlantCardPage_1";

        int pageCount = (plants.Count + PageCardMax - 1) / PageCardMax;
        for (int p = 1; p < pageCount; p++)
        {
            var extraGrid = UnityEngine.Object.Instantiate(firstGrid.gameObject, pageObj.transform);
            extraGrid.name = $"PlantCardPage_{p + 1}";
        }

        var rm = GameAPP.resourcesManager;
        int index = 0;

        for (int p = 0; p < pageCount && index < plants.Count; p++)
        {
            var grid = pageObj.transform.GetChild(p);
            for (int slot = 0; slot < PageCardMax && index < plants.Count; slot++)
            {
                var pt = plants[index++];
                var cardObj = UnityEngine.Object.Instantiate(cardTemplate, grid);
                cardObj.name = pt.ToString();
                cardObj.SetActive(true);

                var cardUI = cardObj.GetComponentInChildren<CardUI>(true);
                if (cardUI == null)
                {
                    ChairLog.Warn($"IZ card template '{cardObj.name}' has no CardUI component.");
                    continue;
                }
                cardUI.gameObject.SetActive(true);

                var sprite = GetPreviewSprite(rm, pt);
                var cardImg = cardUI.transform.childCount > 0 ? cardUI.transform.GetChild(0).GetComponent<Image>() : null;
                if (cardImg != null && sprite != null)
                {
                    cardImg.sprite = sprite;
                    cardImg.SetNativeSize();
                }

                GetPlantCostAndCooldown(pt, out int cost, out _);
                if (cardUI.transform.childCount > 1)
                    UiReflection.TrySetTmpText(cardUI.transform.GetChild(1).gameObject, cost.ToString());

                Mouse.Instance?.ChangeCardSprite(pt, cardUI);

                UiReflection.TryEnableCollider(cardUI.gameObject);

                cardUI.thePlantType = pt;
                cardUI.theSeedType = (int)pt;
                cardUI.theSeedCost = 0;
                cardUI.fullCD = 0f;
                cardUI.CD = 0f;
                cardUI.isAvailable = true;
                cardUI.disabled = false;
                cardUI.isSelected = false;
                cardUI.isPickUp = false;
                cardUI.onCardBank = false;
                cardUI.board = Board.Instance;
            }
        }

        UnityEngine.Object.Destroy(cardTemplate);
        return true;
    }

    private static Transform? FindPageWithCardTemplate(Transform container, string preferredName)
    {
        var preferred = container.FindChild(preferredName);
        if (preferred != null && preferred.GetComponentInChildren<CardUI>(true) != null)
            return preferred;

        for (int i = 0; i < container.childCount; i++)
        {
            var child = container.GetChild(i);
            if (child.name == TabPageName) continue;
            if (child.GetComponentInChildren<CardUI>(true) != null)
                return child;
        }

        return null;
    }

    private static void HideAllPages(Transform container)
    {
        for (int i = 0; i < container.childCount; i++)
            container.GetChild(i).gameObject.SetActive(false);
    }

    private static Sprite? GetPreviewSprite(ResourcesManager? rm, PlantType pt)
    {
        if (rm?.plantPreviews == null) return null;
        if (!rm.plantPreviews.TryGetValue(pt, out var preview) || preview == null) return null;
        return preview.GetComponent<SpriteRenderer>()?.sprite;
    }

    private static void GetPlantCostAndCooldown(PlantType pt, out int cost, out float cd)
    {
        cost = 0;
        cd = 7.5f;

        if (PlantDataManager.PlantData_Default != null &&
            PlantDataManager.PlantData_Default.TryGetValue(pt, out var data) &&
            data != null)
        {
            cost = data.cost;
            cd = data.cd;
            return;
        }

        if (Core.Plants.TryGet((int)pt, out var def) && def != null)
        {
            cost = def.Cost;
            cd = def.Cooldown;
        }
    }
}
