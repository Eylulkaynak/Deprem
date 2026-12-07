using UnityEngine.InputSystem;

namespace AfetUyanisi.News
{
    // Haber prefablarının ortak "devam" girdisi: E / Space / Enter / sol tık.
    public static class NewsInput
    {
        public static bool ContinuePressed()
        {
            return AfetUyanisi.Core.GameInput.ContinuePressed;
        }
    }
}
