using System;
using UnityEngine;

namespace FirstResponse.Practice
{
    public sealed class PracticeStation : MonoBehaviour
    {
        public enum Result { Ready, InTarget, TryAgain }

        [SerializeField] private Rigidbody propBody;
        [SerializeField] private Transform startPose;
        [SerializeField] private BoxCollider targetVolume;

        public Result CurrentResult { get; private set; }
        public event Action<Result> ResultChanged;

        public void BeginAttempt()
        {
            SetResult(Result.Ready);
        }

        public void EvaluateRelease()
        {
            SetResult(ContainsPropCenter() ? Result.InTarget : Result.TryAgain);
        }

        public bool ContainsPropCenter()
        {
            Vector3 point = targetVolume.transform.InverseTransformPoint(propBody.position) - targetVolume.center;
            Vector3 halfSize = targetVolume.size * 0.5f;
            return Mathf.Abs(point.x) <= halfSize.x
                && Mathf.Abs(point.y) <= halfSize.y
                && Mathf.Abs(point.z) <= halfSize.z;
        }

        public void RestoreProp()
        {
            RestoreProp(startPose);
        }

        public void RestoreProp(Transform pose)
        {
            propBody.position = pose.position;
            propBody.rotation = pose.rotation;
            propBody.linearVelocity = Vector3.zero;
            propBody.angularVelocity = Vector3.zero;
            SetResult(Result.Ready);
        }

        private void SetResult(Result result)
        {
            if (CurrentResult == result)
                return;

            CurrentResult = result;
            ResultChanged?.Invoke(result);
        }
    }
}
