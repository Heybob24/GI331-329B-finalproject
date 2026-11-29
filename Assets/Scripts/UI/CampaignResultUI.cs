using UnityEngine;
using UnityEngine.UI;

namespace DreamDungeon
{
    public sealed class CampaignResultUI : MonoBehaviour
    {
        private BattleManager battleManager;
        private Button worldMapButton;
        private Button nextStageButton;

        public void AttachToResultPanel(BattleManager manager, Transform campaignActionRowTransform)
        {
            battleManager = manager;
            if (campaignActionRowTransform == null) return;

            if (worldMapButton == null)
            {
                worldMapButton = CreateLayoutActionButton(campaignActionRowTransform, "ReturnWorldMapButton", "WORLD MAP",
                    new Color(0.20f, 0.36f, 0.54f), OnReturnToWorldMap);
            }

            if (nextStageButton == null)
            {
                nextStageButton = CreateLayoutActionButton(campaignActionRowTransform, "NextStageButton", "NEXT STAGE",
                    new Color(0.18f, 0.56f, 0.34f), OnNextStage);
            }
        }

        public string FormatCampaignResultDetails(bool victory, int wave, int defeated, int coreHp)
        {
            if (BattleSession.IsEndlessBattle)
            {
                string recBadge = BattleSession.IsNewRecordResult ? "\n<color=#FFD966>★ NEW HIGH RECORD! ★</color>" : "";
                int highestWave = EndlessChallengeManager.Instance != null ? EndlessChallengeManager.Instance.HighestEndlessWave : wave;
                int highestScore = EndlessChallengeManager.Instance != null ? EndlessChallengeManager.Instance.HighestEndlessScore : BattleSession.LastRunScore;
                return $"Final Wave Reached: {wave}   (Best: {highestWave})\n" +
                       $"Total Score: {BattleSession.LastRunScore}   (Best: {highestScore})\n" +
                       $"Enemies Defeated: {defeated}   •   Elites: {BattleSession.LastRunElitesDefeated}   •   Bosses: {BattleSession.LastRunBossesDefeated}\n" +
                       $"Run Duration: {BattleSession.LastRunDurationSeconds:0.0}s   •   Core HP: {coreHp}{recBadge}";
            }

            if (BattleSession.IsChallengeBattle)
            {
                ChallengeData ch = EndlessChallengeManager.Instance?.GetChallenge(BattleSession.ChallengeId);
                ChallengeRecordEntry rec = EndlessChallengeManager.Instance?.GetOrCreateChallengeRecord(BattleSession.ChallengeId);
                string chName = ch != null ? ch.challengeName : BattleSession.ChallengeId;
                string objStr = ch != null ? ch.GetObjectivesText() : "Complete challenge waves";
                string badge = victory
                    ? (BattleSession.IsFirstClearResult ? "[FIRST CLEAR BONUS!] " : "[REPLAY CLEAR] ")
                    : "[OBJECTIVE FAILED]";
                if (BattleSession.IsNewRecordResult) badge += " [NEW BEST RECORD ★]";
                int bestScore = rec != null ? rec.bestScore : BattleSession.LastRunScore;

                return $"{chName}   •   {badge}\n" +
                       $"Objective: {objStr}\n" +
                       $"Final Score: {BattleSession.LastRunScore}   (Best Record: {bestScore})\n" +
                       $"Enemies: {defeated}   •   Elites: {BattleSession.LastRunElitesDefeated}   •   Bosses: {BattleSession.LastRunBossesDefeated}   •   Time: {BattleSession.LastRunDurationSeconds:0.0}s";
            }

            if (!BattleSession.IsCampaignBattle)
            {
                return victory
                    ? $"All {wave} Waves Cleared!\nAdventurers Defeated: {defeated}\nCore Integrity: {coreHp} HP"
                    : $"Defeated on Wave {wave}\nAdventurers Defeated: {defeated}\nCore Destroyed";
            }

            string regionStr = FormatReadableId(!string.IsNullOrEmpty(BattleSession.RegionId) ? BattleSession.RegionId : "forgotten_forest");
            string stageStr = FormatReadableId(!string.IsNullOrEmpty(BattleSession.StageId) ? BattleSession.StageId : "forest_stage_1");
            string diffStr = BattleSession.Difficulty.ToString();
            string bossStr = !string.IsNullOrEmpty(BattleSession.StageBossId)
                ? (victory ? $"Boss Defeated: {FormatReadableId(BattleSession.StageBossId)}" : $"Boss Encounter: {FormatReadableId(BattleSession.StageBossId)}")
                : "Boss: None";
            string clearBadges = "";
            if (victory)
            {
                string fc = BattleSession.IsFirstClearResult ? "[FIRST CLEAR] " : "[REPLAY CLEAR] ";
                string pc = BattleSession.IsPerfectClearResult ? "[PERFECT CLEAR]" : "";
                clearBadges = $"\n<color=#FFD966>{fc}{pc}</color>";
            }

            return $"Region: {regionStr}  |  Stage: {stageStr}\n" +
                   $"Difficulty: {diffStr}  |  Wave Reached: {wave}\n" +
                   $"Adventurers Defeated: {defeated}  |  {bossStr}\n" +
                   $"Core HP Remaining: {coreHp} HP{clearBadges}";
        }

        private static string FormatReadableId(string rawId)
        {
            if (string.IsNullOrWhiteSpace(rawId)) return "Unknown";
            string[] parts = rawId.Split('_');
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length > 0)
                {
                    parts[i] = char.ToUpperInvariant(parts[i][0]) + (parts[i].Length > 1 ? parts[i].Substring(1) : string.Empty);
                }
            }
            return string.Join(" ", parts);
        }

        public void RefreshButtonStates(bool victory)
        {
            bool isCampaign = BattleSession.IsCampaignBattle;
            bool isEndless = BattleSession.IsEndlessBattle;
            bool isChallenge = BattleSession.IsChallengeBattle;

            if (worldMapButton != null)
            {
                worldMapButton.gameObject.SetActive(isCampaign || isEndless || isChallenge);
                Text label = worldMapButton.GetComponentInChildren<Text>();
                if (label != null)
                {
                    label.text = isEndless ? "ENDLESS MENU" : (isChallenge ? "CHALLENGES MENU" : "RETURN TO WORLD MAP");
                }
            }
            if (nextStageButton != null)
            {
                string nextStageId = GetNextStageId();
                nextStageButton.gameObject.SetActive(isCampaign && victory && !string.IsNullOrEmpty(nextStageId));
            }
        }

        private string GetNextStageId()
        {
            if (!BattleSession.IsCampaignBattle || string.IsNullOrEmpty(BattleSession.StageId)) return null;
            CampaignManager cm = CampaignManager.Instance ?? FindAnyObjectByType<CampaignManager>();
            CampaignStageData next = cm != null ? cm.GetNextStage(BattleSession.StageId) : null;
            return next != null ? next.stageId : null;
        }

        private void OnReturnToWorldMap()
        {
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click);
            if (BattleSession.IsEndlessBattle)
            {
                battleManager?.ReturnToEndlessMenu();
                return;
            }
            if (BattleSession.IsChallengeBattle)
            {
                battleManager?.ReturnToChallengeMenu();
                return;
            }
            battleManager?.ReturnToWorldMap(null);
        }

        private void OnNextStage()
        {
            AudioManager.Instance?.PlayUISFX(AudioId.UI_Button_Click);
            string nextId = GetNextStageId();
            battleManager?.ReturnToWorldMap(nextId);
        }

        private static Button CreateLayoutActionButton(Transform parent, string name, string label, Color color, UnityEngine.Events.UnityAction action)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.preferredHeight = 76f;

            Image img = go.GetComponent<Image>();
            img.color = color;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.colors = UIThemeManager.Theme.BuildButtonColors(color);
            if (action != null) btn.onClick.AddListener(action);

            GameObject lblGo = new GameObject(name + "Label", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(go.transform, false);
            RectTransform lRt = lblGo.GetComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = new Vector2(10f, 4f);
            lRt.offsetMax = new Vector2(-10f, -4f);

            Text txt = lblGo.GetComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.text = label;
            txt.fontSize = 22;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            return btn;
        }
    }
}
