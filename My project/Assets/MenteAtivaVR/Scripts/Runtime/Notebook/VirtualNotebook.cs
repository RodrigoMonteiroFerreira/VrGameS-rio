using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MenteAtiva
{
    /// <summary>
    /// Caderno 3D do Professor Zé. Abre e fecha, mostra folhas pautadas e permite escrever texto
    /// letra a letra (com o lápis a acompanhar), desenhar linhas, círculos, sinais e relógios,
    /// apagar, substituir e guardar notas importantes (página da esquerda).
    ///
    /// Se os campos da geometria estiverem vazios, o caderno constrói-se sozinho em Awake.
    /// Coordenadas de desenho: "uv" da página direita, (0,0) canto inferior esquerdo, (1,1) superior direito.
    /// Leitor do lado -Z local do caderno.
    /// </summary>
    public class VirtualNotebook : MonoBehaviour
    {
        [Header("Dimensões da página (metros)")]
        [SerializeField] private float pageWidth = 0.32f;
        [SerializeField] private float pageHeight = 0.42f;

        [Header("Materiais")]
        [SerializeField] private Material coverMaterial;
        [SerializeField] private Material boardMaterial;
        [SerializeField] private Material lineMaterial;

        [Header("Referências (opcionais; criadas automaticamente)")]
        [SerializeField] private Transform leftHalf;
        [SerializeField] private RectTransform rightPage;
        [SerializeField] private TextMeshProUGUI pageText;
        [SerializeField] private TextMeshProUGUI notesText;
        [SerializeField] private TextMeshProUGUI coverTitle;
        [SerializeField] private Transform strokesRoot;
        [SerializeField] private RectTransform labelsRoot;
        [SerializeField] private VirtualPencil pencil;

        [Header("Escrita")]
        [SerializeField] private float charactersPerSecond = 12f;
        [SerializeField] private float drawSpeed = 0.6f; // uv por segundo
        [SerializeField] private float strokeWidth = 0.0035f;
        [SerializeField] private Color inkColor = new Color(0.17f, 0.17f, 0.22f);
        [SerializeField] private int maxNotes = 6;
        [SerializeField] private bool startOpen = false;

        private const float PagePxW = 640f;
        private const float PagePxH = 840f;

        private readonly List<LineRenderer> _strokes = new List<LineRenderer>();
        private readonly List<string> _notes = new List<string>();
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();
        private bool _isOpen = true;
        private bool _busy;

        public bool IsOpen => _isOpen;
        public bool IsBusy => _busy;
        public string CurrentText => pageText != null ? pageText.text : "";
        public IReadOnlyList<string> Notes => _notes;
        public VirtualAssistantController Owner { get; set; }
        public VirtualPencil Pencil { get => pencil; set => pencil = value; }

        public event Action<string> OnNoteSaved;

        public static readonly Color Green = new Color(0.15f, 0.6f, 0.25f);
        public static readonly Color Red = new Color(0.8f, 0.2f, 0.2f);
        public static readonly Color Blue = new Color(0.15f, 0.35f, 0.8f);

        private void Awake()
        {
            if (rightPage == null || pageText == null) BuildGeometry();
            ClearInstant();
            SetOpenInstant(startOpen);
        }

        // ================================================================== construção

        private Material MakeMat(Material source, Color color, bool unlit)
        {
            if (source != null) return source;
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find(unlit ? "Unlit/Color" : "Standard");
            var m = new Material(shader) { color = color };
            return m;
        }

        private GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private void BuildGeometry()
        {
            coverMaterial = MakeMat(coverMaterial, new Color(0.55f, 0.18f, 0.15f), false);
            boardMaterial = MakeMat(boardMaterial, new Color(0.45f, 0.14f, 0.12f), false);
            lineMaterial = MakeMat(lineMaterial, inkColor, true);

            float w = pageWidth, h = pageHeight;

            // metade direita (fixa): capa traseira + página
            var rightHalf = new GameObject("MetadeDireita").transform;
            rightHalf.SetParent(transform, false);
            Box("CapaTraseira", rightHalf, new Vector3(w / 2f, 0, 0.006f), new Vector3(w + 0.012f, h + 0.012f, 0.008f), boardMaterial);
            rightPage = BuildPage("PaginaDireita", rightHalf, new Vector3(w / 2f, 0, 0f), true, out pageText);

            strokesRoot = new GameObject("Tracos").transform;
            strokesRoot.SetParent(rightHalf, false);
            strokesRoot.localPosition = new Vector3(0, -h / 2f, -0.0015f);

            labelsRoot = WorldUI.CreateRect("Etiquetas", rightPage);
            WorldUI.Stretch(labelsRoot);

            // metade esquerda (roda na lombada para fechar)
            leftHalf = new GameObject("MetadeEsquerda").transform;
            leftHalf.SetParent(transform, false);
            Box("CapaFrente", leftHalf, new Vector3(-w / 2f, 0, 0.008f), new Vector3(w + 0.012f, h + 0.012f, 0.008f), coverMaterial);
            BuildPage("PaginaEsquerda", leftHalf, new Vector3(-w / 2f, 0, 0f), false, out notesText);

            // título da capa (visível quando fechado)
            var cover = WorldUI.CreateCanvas("TituloCapa", leftHalf, new Vector2(PagePxW, PagePxH),
                new Vector3(-w / 2f, 0, 0.0125f), Quaternion.Euler(0, 180, 0), false);
            cover.transform.localScale = new Vector3(w / PagePxW, h / PagePxH, 1f);
            coverTitle = WorldUI.CreateText(cover.transform, "<size=120%>CADERNO</size>\ndo\n<b>Professor Zé</b>", 64, TextAlignmentOptions.Center);
            coverTitle.GetComponent<ThemedText>().overrideColor = true;
            coverTitle.color = new Color(1f, 0.9f, 0.6f);
            WorldUI.Stretch(coverTitle.rectTransform, 40);

            // lombada
            var spine = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            spine.name = "Lombada";
            Destroy(spine.GetComponent<Collider>());
            spine.transform.SetParent(transform, false);
            spine.transform.localPosition = new Vector3(0, 0, 0.007f);
            spine.transform.localScale = new Vector3(0.018f, h / 2f + 0.006f, 0.018f);
            spine.GetComponent<MeshRenderer>().sharedMaterial = coverMaterial;
        }

        private RectTransform BuildPage(string name, Transform parent, Vector3 pos, bool ruled, out TextMeshProUGUI text)
        {
            var canvas = WorldUI.CreateCanvas(name, parent, new Vector2(PagePxW, PagePxH), pos, Quaternion.identity, false);
            canvas.transform.localScale = new Vector3(pageWidth / PagePxW, pageHeight / PagePxH, 1f);
            var paper = canvas.gameObject.AddComponent<Image>();
            paper.color = new Color(0.99f, 0.97f, 0.91f);
            paper.raycastTarget = false;

            // pauta azul-clara e margem vermelha
            for (float y = PagePxH - 140f; y > 40f; y -= 88f)
            {
                var line = WorldUI.CreatePanel("Pauta", canvas.transform, new Color(0.62f, 0.75f, 0.92f, 0.8f));
                var rt = line.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 0);
                rt.pivot = new Vector2(0, 0.5f);
                rt.anchoredPosition = new Vector2(0, y);
                rt.sizeDelta = new Vector2(PagePxW, 3f);
                line.raycastTarget = false;
            }
            var margin = WorldUI.CreatePanel("Margem", canvas.transform, new Color(0.9f, 0.45f, 0.45f, 0.8f));
            margin.rectTransform.anchorMin = new Vector2(0, 0);
            margin.rectTransform.anchorMax = new Vector2(0, 1);
            margin.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            margin.rectTransform.anchoredPosition = new Vector2(70f, 0);
            margin.rectTransform.sizeDelta = new Vector2(3f, 0);
            margin.raycastTarget = false;

            text = WorldUI.CreateText(canvas.transform, "", ruled ? 66 : 40, TextAlignmentOptions.TopLeft);
            var themed = text.GetComponent<ThemedText>();
            themed.overrideColor = true;
            text.color = inkColor;
            text.lineSpacing = ruled ? 4f : 6f;
            text.fontStyle = FontStyles.Bold;
            var trt = text.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(90f, 40f);
            trt.offsetMax = new Vector2(-30f, -60f);
            return (RectTransform)canvas.transform;
        }

        // ================================================================== abrir / fechar

        public void SetOpenInstant(bool open)
        {
            _isOpen = open;
            if (leftHalf != null) leftHalf.localRotation = Quaternion.Euler(0, open ? 0f : -180f, 0);
        }

        public IEnumerator Open() => Swing(true);
        public IEnumerator Close() => Swing(false);

        private IEnumerator Swing(bool open)
        {
            if (_isOpen == open) yield break;
            _isOpen = open;
            if (leftHalf == null) yield break;
            float from = open ? -180f : 0f, to = open ? 0f : -180f;
            float duration = AccessibilityManager.ReducedMotion ? 0.01f : 0.8f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / duration);
                leftHalf.localRotation = Quaternion.Euler(0, Mathf.Lerp(from, to, k), 0);
                yield return null;
            }
            leftHalf.localRotation = Quaternion.Euler(0, to, 0);
        }

        // ================================================================== escrita

        /// <summary>Escreve texto na página direita, letra a letra, com o lápis a acompanhar.</summary>
        public IEnumerator Write(string text, bool newLine = true)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            if (!_isOpen) yield return Open();
            _busy = true;
            BeginOwnerWriting();

            string existing = pageText.text;
            string combined = string.IsNullOrEmpty(existing) ? text : existing + (newLine ? "\n" : "") + text;

            pageText.text = combined;
            pageText.ForceMeshUpdate();
            if (pageText.preferredHeight > pageText.rectTransform.rect.height)
            {
                // não cabe: começa uma folha nova
                yield return EraseAll();
                BeginOwnerWriting();
                existing = "";
                pageText.text = text;
                pageText.ForceMeshUpdate();
            }

            pageText.maxVisibleCharacters = 0;
            pageText.text = existing;
            pageText.ForceMeshUpdate();
            int start = string.IsNullOrEmpty(existing) ? 0 : pageText.textInfo.characterCount;
            pageText.text = string.IsNullOrEmpty(existing) ? text : combined;
            pageText.maxVisibleCharacters = start;
            pageText.ForceMeshUpdate();
            int total = pageText.textInfo.characterCount;

            float cps = AccessibilityManager.ReducedMotion ? charactersPerSecond * 3f : charactersPerSecond;
            float acc = 0f;
            int visible = start;
            while (visible < total)
            {
                acc += Time.deltaTime * cps;
                while (acc >= 1f && visible < total)
                {
                    acc -= 1f;
                    visible++;
                }
                pageText.maxVisibleCharacters = visible;
                var ci = pageText.textInfo.characterInfo[Mathf.Clamp(visible - 1, 0, total - 1)];
                if (pencil != null)
                {
                    Vector3 local = (ci.bottomLeft + ci.topRight) * 0.5f;
                    pencil.MoveTipTo(pageText.rectTransform.TransformPoint(local) - transform.forward * 0.002f, true);
                }
                yield return null;
            }
            pageText.maxVisibleCharacters = 99999;
            EndOwnerWriting();
            _busy = false;
        }

        /// <summary>Apaga tudo e escreve o novo conteúdo.</summary>
        public IEnumerator Replace(string text)
        {
            yield return EraseAll();
            yield return Write(text, false);
        }

        /// <summary>Animação de apagar (o lápis risca de um lado para o outro) e limpa a página.</summary>
        public IEnumerator EraseAll()
        {
            bool hasContent = !string.IsNullOrEmpty(pageText.text) || _strokes.Count > 0 || labelsRoot.childCount > 0;
            if (!hasContent) yield break;
            if (!_isOpen) { ClearInstant(); yield break; }
            _busy = true;
            BeginOwnerWriting();
            float duration = AccessibilityManager.ReducedMotion ? 0.2f : 0.9f;
            var startColor = pageText.color;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                float k = t / duration;
                if (pencil != null)
                {
                    float u = 0.25f + 0.5f * Mathf.PingPong(t * 4f, 1f);
                    float v = Mathf.Lerp(0.85f, 0.3f, k);
                    pencil.MoveTipTo(PageToWorld(new Vector2(u, v)));
                }
                var c = startColor; c.a = 1f - k;
                pageText.color = c;
                foreach (var s in _strokes)
                {
                    var sc = s.startColor; sc.a = 1f - k;
                    s.startColor = s.endColor = sc;
                }
                yield return null;
            }
            pageText.color = startColor;
            ClearInstant();
            EndOwnerWriting();
            _busy = false;
        }

        public void ClearInstant()
        {
            if (pageText != null) { pageText.text = ""; pageText.maxVisibleCharacters = 99999; }
            foreach (var s in _strokes) if (s != null) Destroy(s.gameObject);
            _strokes.Clear();
            if (labelsRoot != null) WorldUI.ClearChildren(labelsRoot);
        }

        // ================================================================== notas

        /// <summary>Guarda uma nota importante (aparece na página da esquerda).</summary>
        public void SaveNote(string note)
        {
            if (string.IsNullOrWhiteSpace(note)) return;
            _notes.Add(note.Trim());
            while (_notes.Count > maxNotes) _notes.RemoveAt(0);
            RefreshNotes();
            OnNoteSaved?.Invoke(note);
        }

        public void SetNotesHeader(string playerName)
        {
            _header = string.IsNullOrEmpty(playerName) ? "" : playerName;
            RefreshNotes();
        }

        private string _header = "";

        private void RefreshNotes()
        {
            if (notesText == null) return;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<size=130%>NOTAS</size>");
            if (!string.IsNullOrEmpty(_header)) sb.AppendLine($"<i>Caderno de {_header}</i>");
            sb.AppendLine();
            foreach (var n in _notes) sb.AppendLine("• " + n);
            notesText.text = sb.ToString();
        }

        // ================================================================== desenho

        public Vector3 PageToWorld(Vector2 uv)
        {
            return strokesRoot.TransformPoint(new Vector3(uv.x * pageWidth, uv.y * pageHeight, 0f));
        }

        public Vector2 WorldToPage(Vector3 world)
        {
            var l = strokesRoot.InverseTransformPoint(world);
            return new Vector2(l.x / pageWidth, l.y / pageHeight);
        }

        private Material MaterialFor(Color color)
        {
            if (_materials.TryGetValue(color, out var m)) return m;
            m = new Material(lineMaterial) { color = color };
            _materials[color] = m;
            return m;
        }

        private LineRenderer NewStroke(Color color, float widthMultiplier = 1f)
        {
            var go = new GameObject("Traco");
            go.transform.SetParent(strokesRoot, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.sharedMaterial = MaterialFor(color);
            lr.startColor = lr.endColor = color;
            lr.widthMultiplier = strokeWidth * widthMultiplier;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 2;
            lr.alignment = LineAlignment.TransformZ;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = 0;
            _strokes.Add(lr);
            return lr;
        }

        private Vector3 UvToLocal(Vector2 uv) => new Vector3(uv.x * pageWidth, uv.y * pageHeight, 0f);

        /// <summary>Desenha uma linha poligonal na página, animada com o lápis.</summary>
        public IEnumerator DrawPolyline(IList<Vector2> points, Color? color = null, float widthMultiplier = 1f)
        {
            if (points == null || points.Count < 2) yield break;
            if (!_isOpen) yield return Open();
            _busy = true;
            BeginOwnerWriting();
            var lr = NewStroke(color ?? inkColor, widthMultiplier);
            lr.positionCount = 1;
            lr.SetPosition(0, UvToLocal(points[0]));
            float speed = AccessibilityManager.ReducedMotion ? drawSpeed * 3f : drawSpeed;
            for (int i = 1; i < points.Count; i++)
            {
                Vector2 a = points[i - 1], b = points[i];
                float len = Vector2.Distance(a, b);
                float duration = Mathf.Max(0.02f, len / speed);
                lr.positionCount = i + 1;
                for (float t = 0; t < duration; t += Time.deltaTime)
                {
                    Vector2 p = Vector2.Lerp(a, b, t / duration);
                    lr.SetPosition(i, UvToLocal(p));
                    pencil?.MoveTipTo(PageToWorld(p));
                    yield return null;
                }
                lr.SetPosition(i, UvToLocal(b));
            }
            EndOwnerWriting();
            _busy = false;
        }

        public IEnumerator DrawLine(Vector2 a, Vector2 b, Color? color = null) => DrawPolyline(new[] { a, b }, color);

        public IEnumerator DrawArrow(Vector2 a, Vector2 b, Color? color = null)
        {
            yield return DrawLine(a, b, color);
            Vector2 dir = (b - a).normalized;
            Vector2 n = new Vector2(-dir.y, dir.x);
            float s = 0.035f;
            yield return DrawPolyline(new[] { b - dir * s + n * s * 0.7f, b, b - dir * s - n * s * 0.7f }, color);
        }

        public IEnumerator DrawEllipse(Vector2 center, Vector2 radii, Color? color = null, int segments = 36)
        {
            var pts = new List<Vector2>();
            // o lápis começa no topo e dá uma volta e pouco, como à mão
            for (int i = 0; i <= segments + 3; i++)
            {
                float a = Mathf.PI / 2f + i * Mathf.PI * 2f / segments;
                pts.Add(center + new Vector2(Mathf.Cos(a) * radii.x, Mathf.Sin(a) * radii.y));
            }
            yield return DrawPolyline(pts, color);
        }

        public IEnumerator DrawCheck(Vector2 at, float size = 0.08f)
        {
            yield return DrawPolyline(new[]
            {
                at + new Vector2(-size, 0), at + new Vector2(-size * 0.3f, -size * 0.7f), at + new Vector2(size, size)
            }, Green, 2f);
        }

        public IEnumerator DrawCross(Vector2 at, float size = 0.06f)
        {
            yield return DrawLine(at + new Vector2(-size, size), at + new Vector2(size, -size), Red);
            yield return DrawLine(at + new Vector2(size, size), at + new Vector2(-size, -size), Red);
        }

        public IEnumerator DrawStar(Vector2 c, float r = 0.06f)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= 5; i++)
            {
                float a = Mathf.PI / 2f + i * 4f * Mathf.PI / 5f;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * (pageWidth / pageHeight)) * r);
            }
            yield return DrawPolyline(pts, new Color(0.9f, 0.6f, 0.1f), 1.5f);
        }

        /// <summary>Desenha um relógio analógico com ponteiros na página.</summary>
        public IEnumerator DrawClock(Vector2 center, float radius, int hour, int minute)
        {
            float aspect = pageWidth / pageHeight;
            Vector2 R(float r, float angleDeg) =>
                center + new Vector2(Mathf.Sin(angleDeg * Mathf.Deg2Rad) * r, Mathf.Cos(angleDeg * Mathf.Deg2Rad) * r * aspect);

            var circle = new List<Vector2>();
            for (int i = 0; i <= 48; i++) circle.Add(R(radius, i * 7.5f));
            yield return DrawPolyline(circle, null, 1.3f);

            for (int h = 1; h <= 12; h++)
            {
                AddLabel(R(radius * 0.8f, h * 30f), h.ToString(), 34);
            }
            float minuteAngle = minute * 6f;
            float hourAngle = (hour % 12) * 30f + minute * 0.5f;
            yield return DrawPolyline(new[] { center, R(radius * 0.5f, hourAngle) }, null, 2.6f);
            yield return DrawPolyline(new[] { center, R(radius * 0.75f, minuteAngle) }, Blue, 1.6f);
        }

        /// <summary>Escreve um texto pequeno numa posição exata da página (sem animação).</summary>
        public TextMeshProUGUI AddLabel(Vector2 uv, string text, float size = 40f)
        {
            var t = WorldUI.CreateText(labelsRoot, text, size, TextAlignmentOptions.Center);
            t.GetComponent<ThemedText>().overrideColor = true;
            t.color = inkColor;
            t.fontStyle = FontStyles.Bold;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.sizeDelta = new Vector2(80, 60);
            rt.anchoredPosition = new Vector2(uv.x * PagePxW, uv.y * PagePxH);
            return t;
        }

        // ================================================================== localizar texto

        /// <summary>Procura uma palavra escrita na página e devolve a sua posição (centro).</summary>
        public bool TryGetWordBounds(string word, out Vector2 centerUv, out Vector2 sizeUv)
        {
            centerUv = sizeUv = Vector2.zero;
            if (pageText == null || string.IsNullOrEmpty(word)) return false;
            pageText.ForceMeshUpdate();
            var info = pageText.textInfo;
            for (int i = 0; i < info.wordCount; i++)
            {
                var wi = info.wordInfo[i];
                if (!string.Equals(wi.GetWord(), word, StringComparison.OrdinalIgnoreCase)) continue;
                var first = info.characterInfo[wi.firstCharacterIndex];
                var last = info.characterInfo[wi.lastCharacterIndex];
                Vector2 a = WorldToPage(pageText.rectTransform.TransformPoint(first.bottomLeft));
                Vector2 b = WorldToPage(pageText.rectTransform.TransformPoint(last.topRight));
                centerUv = (a + b) * 0.5f;
                sizeUv = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
                return true;
            }
            return false;
        }

        public IEnumerator CircleWord(string word, Color? color = null)
        {
            if (!TryGetWordBounds(word, out var c, out var s)) yield break;
            yield return DrawEllipse(c, new Vector2(s.x * 0.5f + 0.04f, s.y * 0.5f + 0.025f), color ?? Red);
        }

        /// <summary>Sublinha cada linha de texto (ajuda a contar e ler linha a linha).</summary>
        public IEnumerator UnderlineLines(Color? color = null)
        {
            pageText.ForceMeshUpdate();
            var info = pageText.textInfo;
            for (int l = 0; l < info.lineCount; l++)
            {
                var line = info.lineInfo[l];
                if (line.visibleCharacterCount == 0) continue;
                var first = info.characterInfo[line.firstVisibleCharacterIndex];
                var last = info.characterInfo[line.lastVisibleCharacterIndex];
                Vector2 a = WorldToPage(pageText.rectTransform.TransformPoint(first.bottomLeft));
                Vector2 b = WorldToPage(pageText.rectTransform.TransformPoint(last.bottomRight));
                a.y -= 0.012f; b.y = a.y;
                yield return DrawLine(a, b, color ?? Blue);
            }
        }

        public Vector3 GetWordWorld(string word, out bool found)
        {
            found = TryGetWordBounds(word, out var c, out _);
            return found ? PageToWorld(c) : PageToWorld(new Vector2(0.5f, 0.6f));
        }

        // ================================================================== dono

        private void BeginOwnerWriting()
        {
            pencil?.BeginWriting();
            if (Owner != null) Owner.SetState(AssistantState.Writing, 0f);
        }

        private void EndOwnerWriting()
        {
            pencil?.EndWriting();
            if (Owner != null && Owner.State == AssistantState.Writing) Owner.ReturnToBase();
        }
    }
}
