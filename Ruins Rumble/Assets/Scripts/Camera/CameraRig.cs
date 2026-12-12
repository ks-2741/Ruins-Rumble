using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// Shows the camera of whichever team's turn it is (Hero cam / Evil Mage cam) and makes
    /// BoardView use that camera for tile clicks. Put it on an empty GameObject called "CameraRig".
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public GameManager gameManager;
        public BoardView boardView;

        [Header("Cameras (one per side of the table)")]
        public Camera heroCamera;
        public Camera evilCamera;

        Team? shown;

        void Update()
        {
            if (gameManager == null || gameManager.match == null) return;

            Team current = gameManager.match.Current;
            if (shown != current) Show(current);
        }

        public void Show(Team team)
        {
            shown = team;
            Camera active = team == Team.Hero ? heroCamera : evilCamera;

            SetActive(heroCamera, active == heroCamera);
            SetActive(evilCamera, active == evilCamera);

            // Clicks must be raycast from the camera the player is actually looking through.
            if (boardView != null) boardView.cam = active;
        }

        static void SetActive(Camera cam, bool on)
        {
            if (cam == null) return;
            cam.enabled = on;

            // Two enabled AudioListeners cause a Console warning, so only the active one stays on.
            var listener = cam.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = on;
        }
    }
}
