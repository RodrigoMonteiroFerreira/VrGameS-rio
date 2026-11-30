using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Lápis segurado pelo Professor Zé. O lápis é filho da mão direita e está alinhado com o braço,
    /// por isso basta pedir ao <see cref="AssistantArmRig"/> que leve a ponta ao ponto desejado.
    /// Sem dono (Holder nulo), o lápis move-se sozinho, o que permite usar o caderno noutra cena.
    /// </summary>
    public class VirtualPencil : MonoBehaviour
    {
        [Tooltip("Ponta do lápis (grafite).")]
        [SerializeField] private Transform tip;
        [Tooltip("Som de escrita em loop (opcional).")]
        [SerializeField] private AudioSource scratchAudio;
        [Tooltip("Amplitude do pequeno movimento de escrita (metros).")]
        [SerializeField] private float wiggle = 0.004f;

        public AssistantArmRig Holder { get; set; }
        public Transform Tip => tip;
        public bool IsWriting { get; private set; }

        private Vector3 _freeRestPos;
        private Quaternion _freeRestRot;

        private void Awake()
        {
            if (tip == null) tip = transform;
            _freeRestPos = transform.localPosition;
            _freeRestRot = transform.localRotation;
        }

        private float ReachFromHand()
        {
            if (Holder == null || Holder.hand == null) return 0f;
            return Vector3.Distance(Holder.hand.position, tip.position);
        }

        public void BeginWriting()
        {
            IsWriting = true;
            if (scratchAudio != null && !scratchAudio.isPlaying) scratchAudio.Play();
        }

        public void EndWriting()
        {
            IsWriting = false;
            if (scratchAudio != null) scratchAudio.Stop();
            Release();
        }

        /// <summary>Leva a ponta do lápis a um ponto do mundo.</summary>
        public void MoveTipTo(Vector3 worldPoint, bool addWiggle = false)
        {
            if (addWiggle && !AccessibilityManager.ReducedMotion)
                worldPoint += transform.up * Mathf.Sin(Time.time * 40f) * wiggle;

            if (Holder != null)
            {
                Holder.SetTarget(worldPoint, ReachFromHand());
            }
            else
            {
                transform.position += worldPoint - tip.position;
            }
        }

        /// <summary>Aponta a ponta do lápis para um ponto (sem tocar).</summary>
        public void PointAt(Vector3 worldPoint) => MoveTipTo(worldPoint);

        public void Release()
        {
            if (Holder != null) Holder.ClearTarget();
            else
            {
                transform.localPosition = _freeRestPos;
                transform.localRotation = _freeRestRot;
            }
        }
    }
}
