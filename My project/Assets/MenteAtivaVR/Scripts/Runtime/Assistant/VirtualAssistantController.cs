using System;
using System.Collections;
using UnityEngine;

namespace MenteAtiva
{
    /// <summary>
    /// Controlador principal do Professor Zé: máquina de estados (Idle, Talking, Listening, Thinking,
    /// Writing, Helping, Celebrating, Confused, Playful), ligação ao Animator, olhar para o jogador,
    /// pestanejar, boca sincronizada com a voz, deslocação entre pontos e gesto de apontar.
    ///
    /// Animator: parâmetro inteiro "State" (valor de <see cref="AssistantState"/>) e booleano "Walking".
    /// </summary>
    [RequireComponent(typeof(AssistantVoiceController))]
    public class VirtualAssistantController : MonoBehaviour
    {
        public static readonly int StateParam = Animator.StringToHash("State");
        public static readonly int WalkingParam = Animator.StringToHash("Walking");

        [Header("Componentes")]
        [SerializeField] private Animator animator;
        [SerializeField] private AssistantVoiceController voice;
        [SerializeField] private AssistantPersonality personality;
        [SerializeField] private VirtualPencil pencil;
        [SerializeField] private VirtualNotebook notebook;

        [Header("Rig")]
        [SerializeField] private Transform head;
        [SerializeField] private Transform eyeLeft;
        [SerializeField] private Transform eyeRight;
        [SerializeField] private Transform mouth;
        [SerializeField] private AssistantArmRig rightArm;
        [SerializeField] private AssistantArmRig leftArm;

        [Header("Movimento")]
        [SerializeField] private float walkSpeed = 0.75f;
        [SerializeField] private float turnSpeed = 160f;
        [Tooltip("Ângulo máximo que a cabeça roda para seguir o jogador.")]
        [SerializeField] private float maxHeadYaw = 55f;

        [Header("Duração dos estados temporários (s)")]
        [SerializeField] private float celebrateSeconds = 2.4f;
        [SerializeField] private float confusedSeconds = 2.0f;
        [SerializeField] private float playfulSeconds = 2.6f;

        private AssistantState _state = AssistantState.Idle;
        private AssistantState _baseState = AssistantState.Idle;
        private float _stateTimer;
        private bool _walking;
        private Coroutine _walkRoutine;
        private Coroutine _pointRoutine;
        private Vector3 _mouthRestScale;
        private Vector3 _eyeRestScale;
        private float _nextBlink;
        private float _blinkTimer;
        private Quaternion _headRestLocal;

        public AssistantState State => _state;
        public bool IsWalking => _walking;
        public AssistantVoiceController Voice => voice;
        public AssistantPersonality Personality => personality;
        public VirtualPencil Pencil => pencil;
        public VirtualNotebook Notebook => notebook;
        public Transform LookTarget { get; set; }

        public event Action<AssistantState> OnStateChanged;

        private void Awake()
        {
            if (voice == null) voice = GetComponent<AssistantVoiceController>();
            if (personality == null) personality = GetComponent<AssistantPersonality>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (mouth != null) _mouthRestScale = mouth.localScale;
            if (eyeLeft != null) _eyeRestScale = eyeLeft.localScale;
            if (head != null) _headRestLocal = head.localRotation;
            _nextBlink = Time.time + UnityEngine.Random.Range(2f, 5f);
        }

        private void Start()
        {
            if (LookTarget == null && Camera.main != null) LookTarget = Camera.main.transform;
            if (notebook != null) notebook.Owner = this;
            if (pencil != null && rightArm != null) pencil.Holder = rightArm;
            ApplyAnimator();
        }

        // ------------------------------------------------------------------ máquina de estados

        /// <summary>Muda de estado. Estados temporários (Celebrating, Confused, Playful) voltam sozinhos ao estado base.</summary>
        public void SetState(AssistantState state, float holdSeconds = -1f)
        {
            if (holdSeconds < 0f)
            {
                switch (state)
                {
                    case AssistantState.Celebrating: holdSeconds = celebrateSeconds; break;
                    case AssistantState.Confused: holdSeconds = confusedSeconds; break;
                    case AssistantState.Playful: holdSeconds = playfulSeconds; break;
                    default: holdSeconds = 0f; break;
                }
            }
            _stateTimer = holdSeconds;
            if (_state == state) return;
            _state = state;
            ApplyAnimator();
            OnStateChanged?.Invoke(state);
        }

        /// <summary>Estado para onde o Zé regressa (normalmente Idle, ou Listening enquanto espera uma resposta).</summary>
        public void SetBaseState(AssistantState state)
        {
            _baseState = state;
            if (_stateTimer <= 0f && IsPassive(_state)) SetState(state, 0f);
        }

        public void ReturnToBase() => SetState(_baseState, 0f);

        private static bool IsPassive(AssistantState s) =>
            s == AssistantState.Idle || s == AssistantState.Listening || s == AssistantState.Thinking || s == AssistantState.Talking;

        private void Update()
        {
            if (_stateTimer > 0f)
            {
                _stateTimer -= Time.deltaTime;
                if (_stateTimer <= 0f) ReturnToBase();
            }
            ApplyAnimator();
            UpdateFacing();
        }

        private AssistantState AnimatedState()
        {
            // Enquanto fala, os estados passivos mostram a animação de falar.
            if (voice != null && voice.IsSpeaking && IsPassive(_state)) return AssistantState.Talking;
            if (_state == AssistantState.Talking && (voice == null || !voice.IsSpeaking)) return _baseState;
            return _state;
        }

        private void ApplyAnimator()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.SetInteger(StateParam, (int)AnimatedState());
            animator.SetBool(WalkingParam, _walking);
            animator.speed = AccessibilityManager.ReducedMotion ? 0.7f : 1f;
        }

        // ------------------------------------------------------------------ rosto

        private void LateUpdate()
        {
            UpdateHead();
            UpdateBlink();
            UpdateMouth();
        }

        private void UpdateHead()
        {
            if (head == null || LookTarget == null) return;
            Vector3 dir = LookTarget.position - head.position;
            if (dir.sqrMagnitude < 0.01f) return;
            Quaternion world = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Quaternion local = Quaternion.Inverse(head.parent.rotation) * world;
            Vector3 e = local.eulerAngles;
            float yaw = Mathf.Clamp(Mathf.DeltaAngle(0, e.y), -maxHeadYaw, maxHeadYaw);
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0, e.x), -25f, 25f);
            // combina o olhar com a animação (a animação já rodou a cabeça neste frame)
            Quaternion look = Quaternion.Euler(pitch, yaw, 0f);
            float weight = _state == AssistantState.Writing ? 0.25f : 0.8f;
            head.localRotation = Quaternion.Slerp(head.localRotation, look * Quaternion.Inverse(_headRestLocal) * head.localRotation, weight);
        }

        private void UpdateBlink()
        {
            if (eyeLeft == null || eyeRight == null) return;
            if (Time.time >= _nextBlink)
            {
                _blinkTimer = 0.14f;
                _nextBlink = Time.time + UnityEngine.Random.Range(2.5f, 6f);
            }
            float open = 1f;
            if (_blinkTimer > 0f)
            {
                _blinkTimer -= Time.deltaTime;
                open = 0.1f;
            }
            if (_state == AssistantState.Playful) // piscadela
                eyeLeft.localScale = new Vector3(_eyeRestScale.x, _eyeRestScale.y * 0.15f, _eyeRestScale.z);
            else
                eyeLeft.localScale = new Vector3(_eyeRestScale.x, _eyeRestScale.y * open, _eyeRestScale.z);
            eyeRight.localScale = new Vector3(_eyeRestScale.x, _eyeRestScale.y * open, _eyeRestScale.z);
        }

        private void UpdateMouth()
        {
            if (mouth == null) return;
            float open = voice != null ? voice.MouthOpen : 0f;
            float smile = _state == AssistantState.Celebrating || _state == AssistantState.Playful ? 1.35f : 1f;
            mouth.localScale = new Vector3(_mouthRestScale.x * smile, _mouthRestScale.y * (0.35f + open * 2.2f), _mouthRestScale.z);
        }

        // ------------------------------------------------------------------ deslocação

        private void UpdateFacing()
        {
            if (_walking || LookTarget == null) return;
            Vector3 dir = LookTarget.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
            Quaternion target = Quaternion.LookRotation(dir);
            // roda o corpo apenas se o jogador estiver muito de lado
            if (Quaternion.Angle(transform.rotation, target) > 35f || _state == AssistantState.Talking)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * 0.5f * Time.deltaTime);
        }

        /// <summary>Anda até uma posição (no plano). Com "menos animações" muda de sítio diretamente.</summary>
        public Coroutine WalkTo(Vector3 worldPosition)
        {
            if (_walkRoutine != null) StopCoroutine(_walkRoutine);
            _walkRoutine = StartCoroutine(WalkRoutine(worldPosition));
            return _walkRoutine;
        }

        private IEnumerator WalkRoutine(Vector3 target)
        {
            target.y = transform.position.y;
            if (AccessibilityManager.ReducedMotion)
            {
                transform.position = target;
                _walkRoutine = null;
                yield break;
            }
            _walking = true;
            while (true)
            {
                Vector3 to = target - transform.position;
                to.y = 0f;
                if (to.magnitude < 0.03f) break;
                Quaternion face = Quaternion.LookRotation(to.normalized);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, face, turnSpeed * Time.deltaTime);
                if (Quaternion.Angle(transform.rotation, face) < 30f)
                    transform.position = Vector3.MoveTowards(transform.position, target, walkSpeed * Time.deltaTime);
                yield return null;
            }
            transform.position = target;
            _walking = false;
            _walkRoutine = null;
        }

        // ------------------------------------------------------------------ apontar

        /// <summary>Aponta (com o lápis, se estiver na mão direita) para um ponto durante alguns segundos.</summary>
        public Coroutine PointAt(Vector3 worldPoint, float seconds, bool setHelping = true)
        {
            if (_pointRoutine != null) StopCoroutine(_pointRoutine);
            _pointRoutine = StartCoroutine(PointRoutine(worldPoint, seconds, setHelping));
            return _pointRoutine;
        }

        public void StopPointing()
        {
            if (_pointRoutine != null) StopCoroutine(_pointRoutine);
            _pointRoutine = null;
            rightArm?.ClearTarget();
            leftArm?.ClearTarget();
        }

        private IEnumerator PointRoutine(Vector3 point, float seconds, bool setHelping)
        {
            if (setHelping) SetState(AssistantState.Helping, 0f);
            // fica um pouco antes do alvo, para não tocar no objeto
            Vector3 hover = point + (head != null ? (head.position - point).normalized * 0.06f : Vector3.up * 0.06f);
            bool useRight = rightArm != null && (leftArm == null ||
                Vector3.Distance(rightArm.shoulder.position, point) <= Vector3.Distance(leftArm.shoulder.position, point) + 0.2f);
            if (useRight && pencil != null) pencil.PointAt(hover);
            else if (useRight) rightArm.SetTarget(hover);
            else leftArm.SetTarget(hover);
            yield return new WaitForSeconds(seconds);
            rightArm?.ClearTarget();
            leftArm?.ClearTarget();
            if (setHelping && _state == AssistantState.Helping) ReturnToBase();
            _pointRoutine = null;
        }

        // ------------------------------------------------------------------ falar

        public Coroutine Say(string text, AssistantState? gesture = null, string tag = null)
        {
            if (gesture.HasValue) SetState(gesture.Value);
            return voice.Say(text, tag);
        }

        public Coroutine Say(PhraseKey key, string playerName, AssistantState? gesture = null, string tag = null)
        {
            return Say(personality.Get(key, playerName), gesture, tag);
        }
    }
}
