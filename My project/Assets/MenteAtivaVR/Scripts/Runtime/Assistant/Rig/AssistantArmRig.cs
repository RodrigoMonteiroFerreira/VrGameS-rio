using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Braço "elástico" de estilo cartoon para o Professor Zé. Corre depois do Animator (LateUpdate):
    /// quando tem um alvo, roda o ombro para o alvo e estica ligeiramente o braço para que a mão
    /// (ou a ponta do lápis) chegue exatamente ao ponto pretendido. Usado para escrever e apontar.
    /// </summary>
    public class AssistantArmRig : MonoBehaviour
    {
        [Tooltip("Pivot do ombro (rodado pelo Animator).")]
        public Transform shoulder;
        [Tooltip("Malha do braço (cápsula) filha do ombro, centrada no meio do braço.")]
        public Transform armMesh;
        [Tooltip("Mão, filha do ombro, no fim do braço.")]
        public Transform hand;
        [Tooltip("Comprimento do braço em repouso (metros).")]
        public float restLength = 0.55f;
        [Tooltip("Esticamento máximo permitido (1.6 = 60% mais comprido).")]
        public float maxStretch = 1.7f;
        [Tooltip("Velocidade de transição para o alvo.")]
        public float blendSpeed = 8f;

        private Vector3? _target;
        private float _extraReach;
        private float _weight;
        private Vector3 _armMeshRestPos, _armMeshRestScale, _handRestPos;
        private Vector3 _smoothedTarget;

        public bool HasTarget => _target.HasValue;

        private void Awake()
        {
            if (armMesh != null) { _armMeshRestPos = armMesh.localPosition; _armMeshRestScale = armMesh.localScale; }
            if (hand != null) _handRestPos = hand.localPosition;
        }

        /// <summary>Define o ponto que a mão (mais extraReach, ex.: lápis) deve tocar.</summary>
        public void SetTarget(Vector3 worldPoint, float extraReach = 0f)
        {
            if (!_target.HasValue && _weight <= 0.01f) _smoothedTarget = worldPoint;
            _target = worldPoint;
            _extraReach = extraReach;
        }

        public void ClearTarget() => _target = null;

        private void LateUpdate()
        {
            if (shoulder == null) return;
            float goal = _target.HasValue ? 1f : 0f;
            _weight = AccessibilityManager.ReducedMotion ? goal : Mathf.MoveTowards(_weight, goal, Time.deltaTime * blendSpeed * 0.5f);

            if (_weight <= 0.001f)
            {
                RestoreRest();
                return;
            }

            if (_target.HasValue)
                _smoothedTarget = Vector3.Lerp(_smoothedTarget, _target.Value, 1f - Mathf.Exp(-blendSpeed * 2f * Time.deltaTime));

            Vector3 toTarget = _smoothedTarget - shoulder.position;
            float dist = toTarget.magnitude;
            if (dist < 0.01f) return;
            Vector3 dir = toTarget / dist;

            // O braço aponta para -Y local do ombro em repouso.
            Quaternion aim = Quaternion.FromToRotation(Vector3.down, dir);
            shoulder.rotation = Quaternion.Slerp(shoulder.rotation, aim, _weight);

            // Escala local do ombro pode existir; trabalhamos em unidades locais.
            float scale = Mathf.Max(0.0001f, shoulder.lossyScale.y);
            float handDist = Mathf.Clamp((dist - _extraReach) / scale, restLength * 0.6f, restLength * maxStretch);
            float length = Mathf.Lerp(restLength, handDist, _weight);
            ApplyLength(length);
        }

        private void ApplyLength(float length)
        {
            if (armMesh != null)
            {
                float ratio = length / restLength;
                armMesh.localPosition = new Vector3(_armMeshRestPos.x, _armMeshRestPos.y * ratio, _armMeshRestPos.z);
                armMesh.localScale = new Vector3(_armMeshRestScale.x, _armMeshRestScale.y * ratio, _armMeshRestScale.z);
            }
            if (hand != null) hand.localPosition = new Vector3(_handRestPos.x, -length, _handRestPos.z);
        }

        private void RestoreRest()
        {
            if (armMesh != null) { armMesh.localPosition = _armMeshRestPos; armMesh.localScale = _armMeshRestScale; }
            if (hand != null) hand.localPosition = _handRestPos;
        }
    }
}
