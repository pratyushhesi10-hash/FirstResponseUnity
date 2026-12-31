using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FirstResponse.Workshop
{
    public sealed class WorkshopPanel : MonoBehaviour
    {
        public const string OpeningSection = "STATION 17   /   SCHOOL DRILL";
        public const string OpeningMessage = "Workshop drill. You're first on scene.\nAim at a mode and press the index trigger.";
        public const string TimedLabel = "Timed assessment";
        [SerializeField] private WorkshopIncident incident;
        [SerializeField] private Transform eyes;
        [SerializeField] private RectTransform panel;
        [SerializeField] private TMP_Text section, heading, message, clock, timeline;
        [SerializeField] private Button primary, secondary, nextEvents;
        [SerializeField] private TMP_Text primaryLabel, secondaryLabel, nextEventsLabel;
        [SerializeField] private GameObject kitHint, targetHint;

        private Vector3 homePosition, homeScale;
        private Quaternion homeRotation;
        private int displayedSecond = -1;
        private bool inDebrief;
        private const int EventsPerPage = 5;
        private int eventPage;
        private ColorBlock actionColors;
        private Color actionText;

        private void Awake()
        {
            actionColors = primary.colors;
            actionText = primaryLabel.color;
            homePosition = panel.localPosition;
            homeRotation = panel.localRotation;
            homeScale = panel.localScale;
        }

        private void OnEnable()
        {
            incident.Changed += Refresh;
            primary.onClick.AddListener(PressPrimary);
            secondary.onClick.AddListener(PressSecondary);
            nextEvents.onClick.AddListener(AdvanceEvents);
        }

        private void OnDisable()
        {
            incident.Changed -= Refresh;
            primary.onClick.RemoveListener(PressPrimary);
            secondary.onClick.RemoveListener(PressSecondary);
            nextEvents.onClick.RemoveListener(AdvanceEvents);
        }

        private void PressPrimary()
        {
            switch (incident.Phase)
            {
                case RunPhase.ModeSelect: incident.ChooseTraining(); break;
                case RunPhase.Briefing:
                case RunPhase.Debrief: incident.Begin(); break;
                case RunPhase.Running: incident.Recover(); break;
            }
        }

        private void PressSecondary()
        {
            switch (incident.Phase)
            {
                case RunPhase.ModeSelect: incident.ChooseCertification(); break;
                case RunPhase.Running: incident.Exit(); break;
                default: incident.ShowModes(); break;
            }
        }

        private void Refresh()
        {
            var phase = incident.Phase;
            bool running = phase == RunPhase.Running;
            bool training = incident.Mode == RunMode.Training;
            var step = incident.Step;
            kitHint.SetActive(running && training &&
                (step == TrainingStep.FindKit || step == TrainingStep.RetryPlacement));
            targetHint.SetActive(!incident.CareMode && running && training && step == TrainingStep.PlaceKit);

            bool debrief = phase == RunPhase.Debrief;
            panel.sizeDelta = new Vector2(640, debrief ? 494 : running ? 310 : 334);
            eventPage = 0;
            nextEvents.gameObject.SetActive(false);
            if (debrief && !inDebrief) PlaceDebrief();
            if (!debrief && inDebrief)
            {
                panel.SetLocalPositionAndRotation(homePosition, homeRotation);
                panel.localScale = homeScale;
            }
            inDebrief = debrief;
            clock.gameObject.SetActive(running);
            timeline.gameObject.SetActive(debrief);
            message.gameObject.SetActive(!running || training);
            primary.gameObject.SetActive(!running || training);
            bool emphasizeButton = !running || step == TrainingStep.RecoverKit;
            primary.colors = emphasizeButton ? actionColors : secondary.colors;
            primaryLabel.color = emphasizeButton ? actionText : secondaryLabel.color;
            displayedSecond = -1;
            switch (phase)
            {
                case RunPhase.ModeSelect:
                    section.text = OpeningSection;
                    heading.text = incident.CareMode ? "Forearm graze" : "Kit handling";
                    if (incident.Bench)
                    {
                        nextEvents.gameObject.SetActive(true);
                        nextEventsLabel.text = incident.CareMode ? "Handling" : "Care drill";
                    }
                    message.text = OpeningMessage;
                    Buttons("Guided training", TimedLabel);
                    break;
                case RunPhase.Briefing:
                    section.text = training ? "STATION 17   /   GUIDED TRAINING" : "STATION 17   /   TIMED ASSESSMENT";
                    heading.text = "Your assignment";
                    message.text = "A student was hurt. The press has stopped. Place the first-aid kit on the mannequin's forearm pad. " +
                        (training ? "Choose Begin when ready." : $"Begin starts the {incident.TimeLimit:0.#}-second countdown.");
                    if (incident.CareMode)
                        message.text = "Small graze, no bleeding. Hands washed and gloved. Grip + trigger opens kit and packs. " +
                            (training ? "Choose Begin." : $"{incident.TimeLimit:0.#} s. Clean, dry, cover.");
                    Buttons("Begin", "Mode select");
                    break;
                case RunPhase.Running:
                    section.text = training ? "TRAINING   /   WORKSHOP" : "TIMED ASSESSMENT   /   WORKSHOP";
                    heading.text = training ? Prompt(step) : "Time remaining";
                    message.text = training ? Instruction(step) : string.Empty;
                    if (training && incident.CareMode) ShowCare();
                    Buttons(incident.CareMode ? "Restock kit" : "Return kit", "Exit run");
                    SetClockPosition(training);
                    UpdateClock();
                    break;
                case RunPhase.Debrief:
                    var run = incident.Attempt;
                    section.text = training ? "TRAINING   /   DEBRIEF" : "TIMED ASSESSMENT   /   DEBRIEF";
                    heading.text = incident.CareMode && run.Outcome == RunEvent.Completed
                        ? "Exercise complete" : OutcomeTitle(run.Outcome.Value);
                    ShowEvents(run);
                    message.text = incident.CareMode ? CareSummary(run) : Suggestion(run);
                    Buttons("Try again", "Mode select");
                    break;
            }
            var pos = message.rectTransform.anchoredPosition;
            message.rectTransform.anchoredPosition = new Vector2(pos.x, debrief ? -326 : -107);
        }

        private void Update()
        {
            if (incident.Phase == RunPhase.Running) UpdateClock();
        }

        private void UpdateClock()
        {
            bool training = incident.Mode == RunMode.Training;
            int seconds = training ? (int)incident.Elapsed :
                Math.Max(0, (int)Math.Ceiling(incident.TimeLimit - incident.Elapsed));
            if (seconds == displayedSecond) return;
            displayedSecond = seconds;
            clock.text = (training ? "Elapsed    " : string.Empty) + $"{seconds / 60:00}:{seconds % 60:00}";
        }

        private void SetClockPosition(bool training)
        {
            clock.fontSize = training ? 23 : 60;
            clock.rectTransform.anchoredPosition = new Vector2(28, training ? -181 : -106);
        }

        private void Buttons(string first, string second)
        {
            primaryLabel.text = first;
            secondaryLabel.text = second;
        }

        private void PlaceDebrief()
        {
            // Anchor once in the current view. A steep downward gaze shortens the distance
            // so the panel remains in front of the worktop, including at seated height.
            float distance = 0.82f;
            if (Physics.Raycast(eyes.position, eyes.forward, out var hit, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                distance = Mathf.Clamp(hit.distance * 0.72f, 0.30f, distance);
            Vector3 forward = eyes.forward;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, forward);
            if (up.sqrMagnitude < 0.01f) up = eyes.up;
            panel.SetPositionAndRotation(eyes.position + forward * distance, Quaternion.LookRotation(forward, up));
            panel.localScale = homeScale * (distance / 0.90f);
        }

        private void ShowCare()
        {
            var bench = incident.Bench;
            var care = incident.Attempt.Care;
            if (!bench.Open)
            {
                heading.text = "Open the kit";
                message.text = incident.Step == TrainingStep.RecoverKit ? "Use Restock kit to retrieve the case." :
                    bench.Feedback ?? "Grip the red case on the bench. Squeeze the trigger while holding it.";
                return;
            }
            heading.text = care.Required switch
            {
                Supply.Wipe => "1   Clean the graze",
                Supply.Swab => "2   Pat dry",
                _ => "3   Cover the graze"
            };
            var active = bench.Active;
            if (bench.Feedback != null) { message.text = bench.Feedback; return; }
            if (!bench.Deployed) { message.text = "Release grip as the lid opens."; return; }
            if (!active || !active.Ready)
            {
                var label = care.Required == Supply.Swab ? "gauze" : care.Required.ToString().ToLowerInvariant();
                message.text = "Grip the " + label + " packet, then press the trigger to unwrap it.";
                return;
            }
            message.text = care.Required switch
            {
                Supply.Wipe => "Wipe across the graze from left to right. Keep the wipe flat.",
                Supply.Swab when care.State == Gesture.Lift => "Lift the gauze clear of the arm.",
                Supply.Swab => "Pat twice with gauze. Lift between touches.",
                _ when care.State == Gesture.Ready => "Release the grip to leave the dressing.",
                _ => "Hold the dressing flat over the graze until the release cue."
            };
        }

        private static string CareSummary(WorkshopAttempt run)
        {
            if (run.Outcome == RunEvent.Completed)
            {
                double clean = 0, dry = 0;
                foreach (var e in run.Events)
                {
                    if (e.Kind == RunEvent.Cleaned) clean = e.Seconds;
                    if (e.Kind == RunEvent.Dried) dry = e.Seconds;
                }
                return $"Clean {clean:0.0}s    Dry {dry:0.0}s    Cover {run.Elapsed(0):0.0}s\nReplacements  {run.Care.Rejections}   •   Simulation only";
            }
            string tip =
                run.Care.Required == Supply.Wipe ? "Practice a steady wipe." :
                run.Care.Required == Supply.Swab ? "Lift between pats." : "Hold flat before release.";
            return $"Steps  {run.Care.Completed}/3     Replacements  {run.Care.Rejections}     {tip}";
        }

        private static string Prompt(TrainingStep step) => step switch
        {
            TrainingStep.PlaceKit => "Place the kit",
            TrainingStep.RetryPlacement => "Try again",
            TrainingStep.RecoverKit => "Retrieve the kit",
            _ => "Pick up the kit"
        };

        private static string Instruction(TrainingStep step) => step switch
        {
            TrainingStep.PlaceKit => "Hold the kit over the outlined pad, then let go of the grip.",
            TrainingStep.RetryPlacement => "The kit missed the pad. Grip the highlighted kit to retry.",
            TrainingStep.RecoverKit => "Point at Return kit and press the index trigger.",
            _ => "Reach for the red kit and hold the side grip on either controller."
        };

        private static string OutcomeTitle(RunEvent kind) => kind switch
        {
            RunEvent.Completed => "Target reached",
            RunEvent.TimedOut => "Time expired",
            RunEvent.OutOfReach => "Kit out of reach",
            _ => "Run abandoned"
        };

        private static string Stamp(double seconds)
        {
            int tenths = (int)Math.Floor(seconds * 10 + 0.00001);
            return $"{tenths / 600:00}:{tenths / 10 % 60:00}.{tenths % 10}";
        }

        private void AdvanceEvents()
        {
            if (incident.Phase == RunPhase.ModeSelect) { incident.SwitchExercise(); return; }
            if (incident.Phase != RunPhase.Debrief) return;
            eventPage++;
            ShowEvents(incident.Attempt);
        }

        private void ShowEvents(WorkshopAttempt run)
        {
            var text = new StringBuilder();
            text.Append("Elapsed   ").Append(Stamp(run.Events[run.Events.Count - 1].Seconds))
                .Append(incident.CareMode ? "       Steps   " : "       Missed placements   ")
                .Append(incident.CareMode ? run.Care.Completed : run.Misses).AppendLine().AppendLine();
            int pages = (run.Events.Count + EventsPerPage - 1) / EventsPerPage;
            eventPage %= pages;
            nextEvents.gameObject.SetActive(pages > 1);
            nextEventsLabel.text = eventPage + 1 < pages ? $"More   {eventPage + 1}/{pages}" : $"First   {pages}/{pages}";
            int start = eventPage * EventsPerPage;
            int end = Math.Min(start + EventsPerPage, run.Events.Count);
            for (int i = start; i < end; i++)
            {
                var entry = run.Events[i];
                string label = entry.Kind switch
                {
                    RunEvent.Began => "Run began",
                    RunEvent.CaseOpened => "Case opened",
                    RunEvent.SetDown => "Case set down",
                    RunEvent.WipeTaken => "Wipe selected",
                    RunEvent.SwabTaken => "Gauze selected",
                    RunEvent.DressingTaken => "Dressing selected",
                    RunEvent.OpenedPack => "Pack unwrapped",
                    RunEvent.Cleaned => "Wipe stroke recorded",
                    RunEvent.Dried => "Two pats recorded",
                    RunEvent.Covered => "Dressing applied",
                    RunEvent.WrongTool => "Wrong supply",
                    RunEvent.Discarded => "Incomplete use",
                    RunEvent.Completed when incident.CareMode => "Exercise complete",
                    RunEvent.Recovered when incident.CareMode => "Fresh kit issued",
                    RunEvent.Pickup => "Kit picked up",
                    RunEvent.Miss => "Released outside pad",
                    RunEvent.Recovered => "Kit returned",
                    _ => OutcomeTitle(entry.Kind)
                };
                text.Append(Stamp(entry.Seconds)).Append("    ").AppendLine(label);
            }
            timeline.text = text.ToString().TrimEnd();
        }

        private static string Suggestion(WorkshopAttempt run)
        {
            if (run.Outcome == RunEvent.OutOfReach)
                return "The kit fell out of reach. Next time, carry it over the bench.";
            foreach (var entry in run.Events)
                if (entry.Kind == RunEvent.Miss)
                    return $"At {Stamp(entry.Seconds)} you missed the pad. Pause over its center before letting go.";
            if (run.Outcome == RunEvent.Completed)
                return "You placed the kit without a miss. Try the same move with your other hand.";
            if (run.Events.Count == 2)
                return "You ended before pickup. In Training, start by gripping the red kit.";
            return run.Outcome == RunEvent.TimedOut
                ? "Time ran out after pickup. Practice the move from the kit to the pad in Training."
                : "You exited before placing the kit. Try Training and follow the highlighted objects.";
        }
    }
}
