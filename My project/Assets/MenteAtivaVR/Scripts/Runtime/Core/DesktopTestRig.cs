using UnityEngine;
using UnityEngine.InputSystem;

namespace MenteAtiva
{
    /// <summary>
    /// Permite testar o jogo no Editor sem óculos: botão direito do rato para olhar à volta,
    /// clique esquerdo nos botões. Atalhos: P = pausa, C = recentrar.
    /// Desativa-se automaticamente quando há um dispositivo XR ativo.
    /// </summary>
    public class DesktopTestRig : MonoBehaviour
    {
        [SerializeField] private float sensitivity = 0.15f;
        [SerializeField] private float eyeHeight = 1.2f;
        [SerializeField] private MenteAtivaGame game;

        private float _yaw, _pitch;
        private bool _active;

        private void Start()
        {
            _active = !UnityEngine.XR.XRSettings.isDeviceActive;
            if (!_active) { enabled = false; return; }
            var e = transform.eulerAngles;
            _yaw = e.y;
            _pitch = e.x > 180 ? e.x - 360 : e.x;
            if (transform.position.y < 0.5f) transform.position = new Vector3(transform.position.x, eyeHeight, transform.position.z);
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue() * sensitivity;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y, -70f, 70f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            var kb = Keyboard.current;
            if (kb == null || game == null) return;
            if (kb.pKey.wasPressedThisFrame) game.TogglePause();
            if (kb.cKey.wasPressedThisFrame) game.Recenter();
        }
    }
}
