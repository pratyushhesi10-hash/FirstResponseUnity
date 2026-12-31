using System;
using UnityEngine;
using FirstResponse.Practice;

namespace FirstResponse.Workshop
{
    public enum TrainingStep { FindKit, PlaceKit, RetryPlacement, RecoverKit }

    public sealed class WorkshopIncident : MonoBehaviour
    {
        [SerializeField] private WorkshopKit kit;
        [SerializeField] private CareBench care;
        public bool CareMode { get; private set; }
        public CareBench Bench => care;

        private void Awake()
        {
            CareMode = care != null;
            if (care) care.Bind(this, kit);
        }

        public void SwitchExercise()
        {
            if (!care || Phase != RunPhase.ModeSelect) return;
            CareMode = !CareMode;
            ClearAttempt();
        }

        internal bool CheckClock() => StillRunning();
        internal void NotifyCare() => Changed?.Invoke();
        internal void LogCare(RunEvent kind)
        {
            if (!CareMode || !StillRunning()) return;
            Record(kind);
            NotifyCare();
        }

        internal void FinishCare()
        {
            if (CareMode && StillRunning() && Attempt.Care.Completed == 3)
                Finish(RunEvent.Completed, Time.timeAsDouble);
        }
        [SerializeField] private PracticeStation placement;
        [SerializeField] private Transform trainingStart;
        [SerializeField] private Transform certificationStart;
        [SerializeField] private Transform placedPose;
        [SerializeField] private BoxCollider reachableSpace;
        [SerializeField, Min(1f)] private float certificationSeconds = 90f;

        public RunPhase Phase { get; private set; }
        public RunMode Mode { get; private set; }
        public TrainingStep Step { get; private set; }
        public WorkshopAttempt Attempt { get; private set; }
        public float TimeLimit => certificationSeconds;
        public double Elapsed => Attempt?.Elapsed(Time.timeAsDouble) ?? 0;
        public event Action Changed;
        public event Action<RunEvent> EventRecorded;
        private double deadline;
        private bool watchDrop;
        private Transform StartPose => Mode == RunMode.Training ? trainingStart : certificationStart;

        private void OnEnable()
        {
            kit.PickedUp += OnPickup;
            kit.Released += OnRelease;
            kit.Interrupted += OnInterrupted;
        }

        private void OnDisable()
        {
            kit.PickedUp -= OnPickup;
            kit.Released -= OnRelease;
            kit.Interrupted -= OnInterrupted;
        }

        private void Start() => ShowModes();

        public void ShowModes()
        {
            if (Phase == RunPhase.Running) return;
            Phase = RunPhase.ModeSelect;
            Mode = RunMode.Training;
            ClearAttempt();
        }

        public void ChooseTraining() => Choose(RunMode.Training);
        public void ChooseCertification() => Choose(RunMode.Certification);

        private void Choose(RunMode mode)
        {
            if (Phase != RunPhase.ModeSelect) return;
            Mode = mode;
            Phase = RunPhase.Briefing;
            ClearAttempt();
        }

        private void ClearAttempt()
        {
            watchDrop = false;
            Step = TrainingStep.FindKit;
            Attempt = null;
            deadline = 0;
            kit.SetAvailable(false);
            kit.Dock(StartPose);
            if (care) care.ResetBench(CareMode);
            Changed?.Invoke();
        }

        public void Begin()
        {
            if (Phase != RunPhase.Briefing && Phase != RunPhase.Debrief) return;
            if (care) care.ResetBench(CareMode);
            kit.SetAvailable(true);
            placement.RestoreProp(StartPose);
            watchDrop = false;
            Step = TrainingStep.FindKit;
            double now = Time.timeAsDouble;
            Attempt = new WorkshopAttempt(Mode, now);
            deadline = now + certificationSeconds;
            Phase = RunPhase.Running;
            Changed?.Invoke();
        }

        public void Exit()
        {
            if (StillRunning()) Finish(RunEvent.Abandoned, Time.timeAsDouble);
        }

        public void Recover()
        {
            if (!StillRunning() || Mode != RunMode.Training) return;
            if (CareMode)
            {
                // Restart the exercise with fresh simulated consumables while retaining the event history.
                care.ResetBench(true);
                Attempt.Care.Restock();
                kit.SetAvailable(true);
            }
            kit.CancelGrip();
            placement.RestoreProp(StartPose);
            Step = TrainingStep.FindKit;
            watchDrop = false;
            Record(RunEvent.Recovered);
            Changed?.Invoke();
        }

        private bool StillRunning()
        {
            if (Phase != RunPhase.Running) return false;
            if (Mode == RunMode.Certification && Time.timeAsDouble >= deadline)
            {
                Finish(RunEvent.TimedOut, deadline);
                return false;
            }
            return true;
        }

        private void Update()
        {
            if (!StillRunning()) return;
            if (CareMode)
            {
                care.Tick(StartPose);
                if (care.Open || Phase != RunPhase.Running) return;
            }
            if (!watchDrop || kit.Held) return;
            if (!DroppedOutOfReach()) return;
            watchDrop = false;
            if (Mode == RunMode.Certification) Finish(RunEvent.OutOfReach, Time.timeAsDouble);
            else
            {
                Step = TrainingStep.RecoverKit;
                Changed?.Invoke();
            }
        }

        private void OnPickup()
        {
            if (!StillRunning()) return;
            if (Mode == RunMode.Certification && watchDrop && DroppedOutOfReach())
            {
                Finish(RunEvent.OutOfReach, Time.timeAsDouble);
                return;
            }
            Step = TrainingStep.PlaceKit;
            watchDrop = false;
            Record(RunEvent.Pickup);
            Changed?.Invoke();
        }

        private bool DroppedOutOfReach()
        {
            Vector3 local = reachableSpace.transform.InverseTransformPoint(kit.Position);
            var bounds = new Bounds(reachableSpace.center, reachableSpace.size);
            if (local.y < bounds.min.y) return true;
            bool beyondBench = local.x < bounds.min.x || local.x > bounds.max.x ||
                local.z < bounds.min.z || local.z > bounds.max.z;
            return beyondBench && kit.Position.y <= placedPose.position.y;
        }

        private void OnRelease()
        {
            if (!StillRunning()) return;
            if (CareMode)
            {
                Step = TrainingStep.FindKit;
                watchDrop = true;
                Record(RunEvent.SetDown);
                Changed?.Invoke();
                return;
            }
            if (placement.ContainsPropCenter())
            {
                Finish(RunEvent.Completed, Time.timeAsDouble);
                return;
            }
            Step = TrainingStep.RetryPlacement;
            watchDrop = true;
            Record(RunEvent.Miss);
            Changed?.Invoke();
        }

        private void OnInterrupted()
        {
            if (!StillRunning()) return;
            Step = TrainingStep.FindKit;
            watchDrop = true;
            Changed?.Invoke();
        }

        private void Record(RunEvent kind)
        {
            Attempt.Record(kind, Time.timeAsDouble);
            EventRecorded?.Invoke(kind);
        }

        private void Finish(RunEvent result, double at)
        {
            if (Phase != RunPhase.Running) return;
            Phase = RunPhase.Debrief;
            watchDrop = false;
            kit.SetAvailable(false);
            if (CareMode) care.StopUse();
            else if (result == RunEvent.Completed) kit.Dock(placedPose);
            Attempt.Record(result, at);
            EventRecorded?.Invoke(result);
            Changed?.Invoke();
        }
    }
}
