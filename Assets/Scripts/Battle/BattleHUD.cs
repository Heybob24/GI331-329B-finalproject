using UnityEngine;
using UnityEngine.UI;

namespace DreamDungeon
{
    public sealed class BattleHUD : MonoBehaviour
    {
        private BattleManager manager;
        private Text waveText;
        private Text aliveText;
        private Text coreText;
        private Image coreHpFill;
        private Text speedText;
        private Text statusText;
        private Text resultTitleText;
        private Text resultDetailsText;
        private Text resultRewardText;

        private GameObject resultPanel;
        private Transform resultCampaignRow;
        private Button continueButton;
        private Button retryButton;
        private Button returnButton;
        private Button pauseButton;
        private Button speedButton;

        private GameObject bossBarPanel;
        private Text bossNameText;
        private Text bossHpText;
        private Image bossHpFill;
        private Image bossIconImage;
        private CampaignResultUI campaignResultUI;

        private bool paused;

        private void Awake()
        {
            BuildUI();
        }

        public void Bind(BattleManager battle)
        {
            manager = battle;
            Refresh();
        }

        public void Refresh()
        {
            if (manager == null) return;

            if (waveText != null)
            {
                if (BattleSession.IsEndlessBattle)
                    waveText.text = $"ENDLESS WAVE  {manager.CurrentWave}";
                else if (BattleSession.IsChallengeBattle)
                    waveText.text = $"CHALLENGE WAVE  {manager.CurrentWave} / {manager.TotalWaves}";
                else
                    waveText.text = $"WAVE  {manager.CurrentWave} / {manager.TotalWaves}";
            }
            if (aliveText != null)
            {
                if (BattleSession.IsEndlessBattle || BattleSession.IsChallengeBattle)
                    aliveText.text = $"RAIDERS  {manager.LivingAdventurers}   •   SCORE  {manager.LiveScore}";
                else
                    aliveText.text = $"RAIDERS  {manager.LivingAdventurers}";
            }

            if (coreText != null) coreText.text = $"CORE HP  {manager.CoreHP} / {manager.CoreMaxHP}";
            if (coreHpFill != null)
            {
                float ratio = manager.CoreMaxHP > 0 ? (float)manager.CoreHP / manager.CoreMaxHP : 0f;
                coreHpFill.fillAmount = Mathf.Clamp01(ratio);
                coreHpFill.color = ratio > 0.5f ? new Color(0.25f, 0.88f, 0.40f) : (ratio > 0.25f ? new Color(0.95f, 0.72f, 0.2f) : new Color(0.92f, 0.25f, 0.25f));
            }

            if (speedText != null) speedText.text = $"x{manager.Speed:0}";
            if (statusText != null) statusText.text = manager.Status;
            if (pauseButton != null) SetButtonLabel(pauseButton, paused ? "RESUME" : "PAUSE");

            // Boss Health Bar refresh
            if (bossBarPanel != null)
            {
                BossBattleActor activeBoss = null;
                if (manager.Bosses != null)
                {
                    for (int i = 0; i < manager.Bosses.Count; i++)
                    {
                        if (manager.Bosses[i] != null && manager.Bosses[i].IsAlive)
                        {
                            activeBoss = manager.Bosses[i];
                            break;
                        }
                    }
                }

                if (activeBoss != null)
                {
                    bossBarPanel.SetActive(true);
                    if (bossIconImage != null)
                    {
                        Sprite bSprite = activeBoss.Definition != null ? activeBoss.Definition.bossIcon : null;
                        bossIconImage.sprite = bSprite;
                        bossIconImage.color = bSprite != null ? Color.white : (activeBoss.Definition != null ? activeBoss.Definition.bossColor : Color.red);
                        bossIconImage.preserveAspect = true;
                    }
                    if (bossNameText != null)
                    {
                        string rageText = activeBoss.PhaseController != null && activeBoss.PhaseController.IsEnraged ? " <color=red>[ENRAGED]</color>" : "";
                        bossNameText.text = $"BOSS: {activeBoss.Name}{rageText}";
                    }
                    if (bossHpText != null)
                    {
                        bossHpText.text = $"{activeBoss.CurrentHP} / {activeBoss.MaxHP}";
                    }
                    if (bossHpFill != null)
                    {
                        float bRatio = activeBoss.MaxHP > 0 ? (float)activeBoss.CurrentHP / activeBoss.MaxHP : 0f;
                        bossHpFill.fillAmount = Mathf.Clamp01(bRatio);
                    }
                }
                else if (manager.ActiveWaveBoss != null && manager.ActiveWaveBoss.IsAlive)
                {
                    AdventurerActor waveBoss = manager.ActiveWaveBoss;
                    bossBarPanel.SetActive(true);
                    if (bossIconImage != null)
                    {
                        Sprite bSprite = waveBoss.Definition != null ? waveBoss.Definition.icon : null;
                        bossIconImage.sprite = bSprite;
                        bossIconImage.color = Color.white;
                        bossIconImage.preserveAspect = true;
                    }
                    if (bossNameText != null)
                    {
                        bossNameText.text = $"BOSS WAVE: {waveBoss.Name}";
                    }
                    if (bossHpText != null)
                    {
                        bossHpText.text = $"{waveBoss.CurrentHP} / {waveBoss.MaxHP}";
                    }
                    if (bossHpFill != null)
                    {
                        float bRatio = waveBoss.MaxHP > 0 ? (float)waveBoss.CurrentHP / waveBoss.MaxHP : 0f;
                        bossHpFill.fillAmount = Mathf.Clamp01(bRatio);
                    }
                }
                else
                {
                    bossBarPanel.SetActive(false);
                }
            }
        }

        public void ShowResult(
            bool victory,
            int wave,
            int defeated,
            int coreHp,
            int gold,
            int soul,
            int exp,
            int baseGold = -1,
            int treasureBonusGold = 0,
            int boosterBonusGold = 0)
        {
            if (resultPanel != null) resultPanel.SetActive(true);

            if (campaignResultUI == null)
            {
                campaignResultUI = gameObject.GetComponent<CampaignResultUI>() ?? gameObject.AddComponent<CampaignResultUI>();
            }
            if (resultPanel != null)
            {
                campaignResultUI.AttachToResultPanel(manager, resultCampaignRow != null ? resultCampaignRow : resultPanel.transform);
                campaignResultUI.RefreshButtonStates(victory);
                if (resultCampaignRow != null)
                {
                    bool showCampaignRow = BattleSession.IsCampaignBattle || BattleSession.IsEndlessBattle || BattleSession.IsChallengeBattle;
                    resultCampaignRow.gameObject.SetActive(showCampaignRow);
                }
            }

            if (resultTitleText != null)
            {
                if (BattleSession.IsEndlessBattle)
                {
                    resultTitleText.text = BattleSession.IsNewRecordResult ? "ENDLESS RUN - NEW RECORD!" : "ENDLESS RUN COMPLETE";
                    resultTitleText.color = new Color(0.96f, 0.82f, 0.35f);
                }
                else if (BattleSession.IsChallengeBattle)
                {
                    resultTitleText.text = victory ? "CHALLENGE COMPLETED!" : "CHALLENGE FAILED";
                    resultTitleText.color = victory ? new Color(0.35f, 0.96f, 0.55f) : new Color(0.95f, 0.35f, 0.35f);
                }
                else
                {
                    resultTitleText.text = victory ? "VICTORY!" : "DEFEAT";
                    resultTitleText.color = victory ? new Color(0.96f, 0.82f, 0.35f) : new Color(0.95f, 0.35f, 0.35f);
                }
            }

            if (resultDetailsText != null)
            {
                resultDetailsText.text = campaignResultUI != null
                    ? campaignResultUI.FormatCampaignResultDetails(victory, wave, defeated, coreHp)
                    : (victory
                        ? $"All {wave} Waves Cleared!\nAdventurers Defeated: {defeated}\nCore Integrity: {coreHp} HP"
                        : $"Defeated on Wave {wave}\nAdventurers Defeated: {defeated}\nCore Destroyed");
            }

            if (resultRewardText != null)
            {
                bool showExp = victory || BattleSession.IsEndlessBattle;
                bool hasGoldBreakdown = gold > 0 && (treasureBonusGold > 0 || boosterBonusGold > 0);
                if (hasGoldBreakdown)
                {
                    int displayBaseGold = baseGold >= 0 ? baseGold : Mathf.Max(0, gold - treasureBonusGold - boosterBonusGold);
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    sb.AppendLine("REWARDS");
                    sb.AppendLine($"Base Gold: +{displayBaseGold:N0}");
                    if (treasureBonusGold > 0)
                    {
                        sb.AppendLine($"Treasure Room Bonus: +{treasureBonusGold:N0}");
                    }
                    if (boosterBonusGold > 0)
                    {
                        sb.AppendLine($"Booster Bonus: +{boosterBonusGold:N0}");
                    }
                    sb.Append(showExp
                        ? $"Total Gold: +{gold:N0}   |   Soul +{soul:N0}   |   EXP +{exp:N0}"
                        : $"Total Gold: +{gold:N0}   |   Soul +{soul:N0}");
                    resultRewardText.text = sb.ToString();
                }
                else
                {
                    resultRewardText.text = showExp
                        ? $"REWARDS\nGold +{gold:N0}    |    Soul +{soul:N0}    |    EXP +{exp:N0}"
                        : (gold > 0 || soul > 0 ? $"REWARDS\nGold +{gold:N0}    |    Soul +{soul:N0}" : "No rewards claimed.");
                }
            }

            bool isSpecialMode = BattleSession.IsCampaignBattle || BattleSession.IsEndlessBattle || BattleSession.IsChallengeBattle;
            if (continueButton != null) continueButton.gameObject.SetActive(victory && !isSpecialMode);
            if (retryButton != null) retryButton.gameObject.SetActive(!victory || BattleSession.IsEndlessBattle || BattleSession.IsChallengeBattle);
            if (returnButton != null) returnButton.gameObject.SetActive(true);

            Refresh();
        }

        public void ShowError(string message)
        {
            if (resultPanel != null) resultPanel.SetActive(true);

            if (resultTitleText != null)
            {
                resultTitleText.text = "RAID CANNOT START";
                resultTitleText.color = new Color(0.95f, 0.4f, 0.35f);
            }

            if (resultDetailsText != null)
            {
                resultDetailsText.text = message;
            }

            if (resultRewardText != null)
            {
                resultRewardText.text = string.Empty;
            }

            if (continueButton != null) continueButton.gameObject.SetActive(false);
            if (retryButton != null) retryButton.gameObject.SetActive(false);
            if (returnButton != null) returnButton.gameObject.SetActive(true);

            Refresh();
        }

        private void BuildUI()
        {
            if (GetComponentInChildren<Canvas>() != null) return;

            GameObject canvasObject = new GameObject("BattleCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform safe = MakeRect("SafeAreaRoot", canvasObject.transform);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaController>();

            // --- Top HUD Panel (Compact 260px) ---
            RectTransform hudTop = Panel(safe, "HudTop", new Color(0.04f, 0.05f, 0.08f, 0.90f),
                                         new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 260f));

            waveText = Label(hudTop, "WaveLabel", "WAVE  1 / 5", 32,
                             new Vector2(0.04f, 0.65f), new Vector2(0.55f, 0.95f), Vector2.zero);
            waveText.alignment = TextAnchor.MiddleLeft;

            aliveText = Label(hudTop, "AliveLabel", "RAIDERS  0", 24,
                              new Vector2(0.04f, 0.38f), new Vector2(0.55f, 0.65f), Vector2.zero);
            aliveText.alignment = TextAnchor.MiddleLeft;
            aliveText.color = new Color(0.9f, 0.85f, 0.7f);

            // Core HP Label & Bar
            coreText = Label(hudTop, "CoreLabel", "CORE HP  500 / 500", 22,
                             new Vector2(0.04f, 0.12f), new Vector2(0.38f, 0.38f), Vector2.zero);
            coreText.alignment = TextAnchor.MiddleLeft;

            RectTransform coreBarBg = Panel(hudTop, "CoreBarBg", new Color(0.12f, 0.10f, 0.15f),
                                            new Vector2(0.38f, 0.16f), new Vector2(0.68f, 0.34f), new Vector2(0.5f, 0.5f), Vector2.zero);
            RectTransform coreBarFillRt = Panel(coreBarBg, "CoreBarFill", new Color(0.28f, 0.90f, 0.38f),
                                                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero);
            coreHpFill = coreBarFillRt.GetComponent<Image>();
            coreHpFill.type = Image.Type.Filled;
            coreHpFill.fillMethod = Image.FillMethod.Horizontal;
            coreHpFill.fillAmount = 1f;

            // Speed & Pause buttons (anchored to top-right with fixed touchable dimensions)
            speedButton = FixedButton(hudTop, "SpeedButton", "x1", new Vector2(1f, 1f), new Vector2(-230f, -60f), new Vector2(120f, 68f), OnSpeed);
            speedText = speedButton.GetComponentInChildren<Text>();

            pauseButton = FixedButton(hudTop, "PauseButton", "PAUSE", new Vector2(1f, 1f), new Vector2(-95f, -60f), new Vector2(130f, 68f), OnPause);

            // Status notification bar at bottom of Top HUD
            statusText = Label(hudTop, "StatusLabel", "Preparing raid…", 20,
                               new Vector2(0.04f, 0.01f), new Vector2(0.96f, 0.14f), Vector2.zero);
            statusText.color = new Color(0.75f, 0.80f, 0.85f);

            // --- Boss Health Bar Panel (Visible when Boss is alive) ---
            RectTransform bossRt = Panel(safe, "BossBarPanel", new Color(0.12f, 0.03f, 0.03f, 0.92f),
                                         new Vector2(0.04f, 1f), new Vector2(0.96f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 75f));
            bossRt.anchoredPosition = new Vector2(0f, -270f);
            bossBarPanel = bossRt.gameObject;

            RectTransform bossIconRt = Panel(bossRt, "BossIcon", Color.white,
                                             new Vector2(0.015f, 0.12f), new Vector2(0.085f, 0.88f), new Vector2(0.5f, 0.5f), Vector2.zero);
            bossIconImage = bossIconRt.GetComponent<Image>();
            bossIconImage.preserveAspect = true;

            bossNameText = Label(bossRt, "BossName", "BOSS: Cave Dragon", 22,
                                 new Vector2(0.10f, 0.52f), new Vector2(0.60f, 0.95f), Vector2.zero);
            bossNameText.alignment = TextAnchor.MiddleLeft;
            bossNameText.color = new Color(1f, 0.85f, 0.4f);

            bossHpText = Label(bossRt, "BossHP", "1500 / 1500", 20,
                               new Vector2(0.60f, 0.52f), new Vector2(0.96f, 0.95f), Vector2.zero);
            bossHpText.alignment = TextAnchor.MiddleRight;
            bossHpText.color = new Color(0.9f, 0.9f, 0.9f);

            RectTransform bossBarBg = Panel(bossRt, "BossBarBg", new Color(0.2f, 0.05f, 0.05f),
                                            new Vector2(0.10f, 0.12f), new Vector2(0.96f, 0.44f), new Vector2(0.5f, 0.5f), Vector2.zero);
            RectTransform bossBarFillRt = Panel(bossBarBg, "BossBarFill", new Color(0.95f, 0.22f, 0.22f),
                                                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero);
            bossHpFill = bossBarFillRt.GetComponent<Image>();
            bossHpFill.type = Image.Type.Filled;
            bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpFill.fillAmount = 1f;

            bossBarPanel.SetActive(false);

            // --- Result Panel Overlay (Dark Fantasy Clean Layout) ---
            resultPanel = Panel(safe, "ResultPanel", new Color(0.02f, 0.02f, 0.06f, 0.86f),
                                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero).gameObject;

            RectTransform resultCard = Panel(resultPanel.transform, "ResultCard", new Color(0.075f, 0.060f, 0.155f, 0.98f),
                                             new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.86f), new Vector2(0.5f, 0.5f), Vector2.zero);

            // Top & Bottom Gold Accent Borders
            RectTransform topLine = Panel(resultCard, "TopBorder", new Color(0.90f, 0.70f, 0.25f, 0.95f),
                                          new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 4f));
            RectTransform botLine = Panel(resultCard, "BottomBorder", new Color(0.56f, 0.32f, 0.88f, 0.90f),
                                          new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f));

            GameObject contentGo = new GameObject("ResultContent", typeof(RectTransform), typeof(VerticalLayoutGroup));
            contentGo.transform.SetParent(resultCard, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = new Vector2(36f, 34f);
            contentRt.offsetMax = new Vector2(-36f, -34f);

            VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 18f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 1. Title
            GameObject titleBox = new GameObject("ResultTitleBox", typeof(RectTransform), typeof(LayoutElement));
            titleBox.transform.SetParent(contentRt, false);
            titleBox.GetComponent<LayoutElement>().preferredHeight = 76f;
            resultTitleText = Label(titleBox.transform, "ResultTitle", "VICTORY!", 50, Vector2.zero, Vector2.one, Vector2.zero);

            // 2. Divider
            GameObject divider = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            divider.transform.SetParent(contentRt, false);
            divider.GetComponent<LayoutElement>().preferredHeight = 3f;
            divider.GetComponent<Image>().color = new Color(0.84f, 0.64f, 0.24f, 0.65f);

            // 3. Details Box
            GameObject detailsBox = new GameObject("DetailsBox", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            detailsBox.transform.SetParent(contentRt, false);
            detailsBox.GetComponent<LayoutElement>().preferredHeight = 250f;
            detailsBox.GetComponent<Image>().color = new Color(0.11f, 0.09f, 0.22f, 0.96f);
            resultDetailsText = Label(detailsBox.transform, "ResultDetails", "", 24, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.94f), Vector2.zero);
            resultDetailsText.lineSpacing = 1.25f;

            // 4. Rewards Box
            GameObject rewardBox = new GameObject("RewardBox", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            rewardBox.transform.SetParent(contentRt, false);
            rewardBox.GetComponent<LayoutElement>().preferredHeight = 160f;
            rewardBox.GetComponent<Image>().color = new Color(0.16f, 0.12f, 0.07f, 0.96f);
            resultRewardText = Label(rewardBox.transform, "ResultReward", "", 25, new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.94f), Vector2.zero);
            resultRewardText.color = new Color(0.98f, 0.85f, 0.42f);
            resultRewardText.lineSpacing = 1.18f;
            resultRewardText.resizeTextForBestFit = true;
            resultRewardText.resizeTextMinSize = 16;
            resultRewardText.resizeTextMaxSize = 25;

            // 5. Flexible Spacer
            GameObject spacer = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            spacer.transform.SetParent(contentRt, false);
            spacer.GetComponent<LayoutElement>().flexibleHeight = 1f;

            // 6. Campaign / Endless / Challenge Action Row (HorizontalLayoutGroup — never overlaps!)
            GameObject campRow = new GameObject("CampaignActionRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            campRow.transform.SetParent(contentRt, false);
            campRow.GetComponent<LayoutElement>().preferredHeight = 78f;
            HorizontalLayoutGroup cHlg = campRow.GetComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 16f;
            cHlg.childControlWidth = true;
            cHlg.childControlHeight = true;
            cHlg.childForceExpandWidth = true;
            cHlg.childForceExpandHeight = true;
            resultCampaignRow = campRow.transform;

            // 7. Standard Action Buttons (LayoutElement driven — clean vertical stack)
            continueButton = CreateLayoutResultButton(contentRt, "ContinueButton", "CONTINUE",
                new Color(0.18f, 0.56f, 0.34f, 1f), 76f, () => { AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click); manager?.ContinueToDungeon(); });

            retryButton = CreateLayoutResultButton(contentRt, "RetryButton", "RETRY",
                new Color(0.84f, 0.54f, 0.14f, 1f), 76f, () => { AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click); manager?.Retry(); });

            returnButton = CreateLayoutResultButton(contentRt, "ReturnButton", "RETURN TO DUNGEON",
                new Color(0.28f, 0.18f, 0.48f, 1f), 74f, () => { AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click); manager?.ContinueToDungeon(); });

            resultPanel.SetActive(false);
        }

        private Button CreateLayoutResultButton(Transform parent, string name, string text, Color bgColor, float height, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            Image img = go.GetComponent<Image>();
            img.color = bgColor;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.colors = UIThemeManager.Theme.BuildButtonColors(bgColor);
            if (action != null) btn.onClick.AddListener(action);

            Text lbl = Label(go.transform, "Label", text, 24, Vector2.zero, Vector2.one, Vector2.zero);
            lbl.color = Color.white;
            return btn;
        }

        private void OnPause()
        {
            if (manager == null) return;
            paused = !paused;
            manager.SetPaused(paused);
            Refresh();
        }

        private void OnSpeed()
        {
            manager?.CycleSpeed();
            Refresh();
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private static RectTransform Panel(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return rt;
        }

        private static Text Label(Transform parent, string name, string value, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Text text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static Button Button(Transform parent, string name, string label, Vector2 anchor, Vector2 size, UnityEngine.Events.UnityAction action)
        {
            RectTransform rt = Panel(parent, name, new Color(0.28f, 0.20f, 0.35f, 0.96f), anchor, anchor, new Vector2(0.5f, 0.5f), new Vector2(size.x * 1080f, size.y * 1920f));
            Button button = rt.gameObject.AddComponent<Button>();
            button.onClick.AddListener(action);

            RectTransform textRect = MakeRect("Label", rt);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textRect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = label;
            text.fontSize = 25;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            return button;
        }

        private static Button FixedButton(Transform parent, string name, string label, Vector2 anchor, Vector2 anchoredPosition, Vector2 sizeDelta, UnityEngine.Events.UnityAction action)
        {
            RectTransform rt = MakeRect(name, parent);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPosition;
            rt.sizeDelta = sizeDelta;

            Image img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.24f, 0.18f, 0.32f, 0.96f);

            Button button = rt.gameObject.AddComponent<Button>();
            button.onClick.AddListener(action);

            RectTransform textRect = MakeRect("Label", rt);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;

            Text text = textRect.gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = label;
            text.fontSize = 22;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.fontStyle = FontStyle.Bold;

            return button;
        }

        private static void SetButtonLabel(Button button, string label)
        {
            Text text = button != null ? button.GetComponentInChildren<Text>() : null;
            if (text != null) text.text = label;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
