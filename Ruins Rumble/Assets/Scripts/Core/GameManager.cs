using UnityEngine;

namespace RuinsRumble
{
    public class GameManager : MonoBehaviour
    {
        public TurnActions actions = new TurnActions();

        void Start()
        {
            actions.StartTurn();
            Debug.Log($"Actions remaining: {actions.Remaining}");
        }
    }
}