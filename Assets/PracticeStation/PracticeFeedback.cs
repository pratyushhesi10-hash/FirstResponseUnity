using TMPro;
using UnityEngine;

namespace FirstResponse.Practice
{
    public sealed class PracticeFeedback : MonoBehaviour
    {
        [SerializeField] private PracticeStation station;
        [SerializeField] private TMP_Text message;

        private void OnEnable()
        {
            station.ResultChanged += ShowResult;
            ShowResult(station.CurrentResult);
        }

        private void OnDisable()
        {
            station.ResultChanged -= ShowResult;
        }

        private void ShowResult(PracticeStation.Result result)
        {
            message.text = result switch
            {
                PracticeStation.Result.InTarget => "In target",
                PracticeStation.Result.TryAgain => "Try again",
                _ => string.Empty
            };
        }
    }
}
