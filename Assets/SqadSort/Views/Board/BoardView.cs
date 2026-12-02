using System;
using System.Collections.Generic;
using LitMotion;
using TMPro;
using UnityEngine;

namespace Game.Views
{
    /// <summary>
    /// The 3D play board: authored plaza modules, tube trays and buddies under
    /// the screen's WorldRoot. The board lies on its content's local XZ plane (Y up) and the content is
    /// tilted back by <see cref="_tiltDegrees"/> under the orthographic GamePlay camera — the 3/4 view
    /// (GDD §6) without a second camera.
    ///
    /// Speaks <b>grid cells</b> (game units, rule #10), never screen coordinates; a tap comes back as a
    /// buddy id. Holds no rules: the controller decides what moves where and in which order, this only
    /// lays it out and animates it (rule #8). Look values (sizes, tones, tilt) live on the prefab; the
    /// squad palette comes from the <see cref="LookLibrary"/>.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        [Header("Structure")]
        [SerializeField] private Transform _content;
        [SerializeField] private MeshRenderer _ground;

        [Header("Materials")]
        [Tooltip("URP Lit, white; every piece is tinted through a property block.")]
        [SerializeField] private Material _lit;

        [Header("Look")]
        [SerializeField] private LookLibrary _look;
        [Tooltip("How far the board plane leans back from facing the camera, degrees. 0 = top-down, 90 = edge-on.")]
        [SerializeField] private float _tiltDegrees;
        [Tooltip("Centre-to-centre distance between neighbouring cells, world units.")]
        [SerializeField] private float _pitch;
        [SerializeField] private BuddyView.Shape _buddy;
        [Tooltip("How far a buddy turns from standing on the board (0) to facing the camera square-on (1).")]
        [Range(0f, 1f)]
        [SerializeField] private float _buddyUpright;
        [Tooltip("How far a buddy floats toward the camera off the board plane, so the tilted floor never cuts it.")]
        [SerializeField] private float _buddyLift;
        [Tooltip("Plaza tile: width/depth fraction of the pitch, and thickness.")]
        [SerializeField] private float _tileFill;
        [SerializeField] private float _tileThickness;
        [SerializeField] private Color _tileColor;
        [SerializeField] private Color _rejectFlash;
        [Tooltip("Plaza bed under the tiles, and the raised rim around the plaza's outer edge (open where a tube joins).")]
        [SerializeField] private Color _plazaFloorColor;
        [SerializeField] private Color _rimColor;
        [SerializeField] private float _rimWidth;
        [SerializeField] private float _rimHeight;
        [Tooltip("Tube tray: floor thickness, wall thickness and height, extra length past the outer slots.")]
        [SerializeField] private float _trayFloor;
        [SerializeField] private float _trayWall;
        [SerializeField] private float _trayWallHeight;
        [SerializeField] private float _trayPad;
        [SerializeField] private Color _trayColor;
        [SerializeField] private Color _trayWallColor;
        [Tooltip("The open end of a tube: coloured caps on the side walls, and how long they are.")]
        [SerializeField] private Color _trayMouthColor;
        [SerializeField] private float _mouthTipLength;
        [Tooltip("House: height of the walls; the roof shade (blended over the house colour by its alpha) and the door tone.")]
        [SerializeField] private float _houseHeight;
        [SerializeField] private Color _roofColor;
        [SerializeField] private Color _doorColor;
        [SerializeField] private Color _groundColor;
        [Tooltip("World z of the ground plane — behind the tilted board (the camera looks down +z; the rig clips past +1000).")]
        [SerializeField] private float _groundDepth;

        [Header("Authored mockup meshes")]
        [SerializeField] private GameObject _queueModel;
        [SerializeField] private GameObject _cellModel;
        [SerializeField] private GameObject _edgeModel;
        [Tooltip("Locked-house cover over a whole tray (same 1.28 × 4.6 footprint as the queue model, door at +Z). Its " +
                 "M_purple_* materials are recoloured to the house's squad colour; white, gold and ink stay as authored.")]
        [SerializeField] private GameObject _houseModel;
        [SerializeField] private float _modelCellSize = 1.15f;
        [SerializeField] private float _characterScale = 100f;
        [Header("2D duck prototype")]
        [SerializeField] private Spine.Unity.SkeletonDataAsset _duckSpine;
        [SerializeField] private int _duckSpineColorId = 6;
        [Tooltip("Optional duck art indexed by squad colour; empty entries retain their authored character.")]
        [SerializeField] private Spine.Unity.SkeletonDataAsset[] _duckVariants;
        [Tooltip("Neutral duck with tintable body slots for the remaining squad colours.")]
        [SerializeField] private Spine.Unity.SkeletonDataAsset _duckPaletteBase;
        [SerializeField] private float _duckSpineScale = 0.42f;
        [Tooltip("Camera-facing depth offset in board units so the 2D feet clear the tray floor.")]
        [SerializeField] private float _duckSpineDepth = 16f;

        [Header("Locked Container (ice)")]
        [Tooltip("Transparent URP Lit, white; the ice block and its shards are tinted through a property block.")]
        [SerializeField] private Material _iceMaterial;
        [SerializeField] private Color _iceColor = new Color(0.55f, 0.83f, 1f, 0.72f);
        [Tooltip("The frosted top face laid over the block.")]
        [SerializeField] private Color _iceFrostColor = new Color(0.92f, 0.98f, 1f, 0.45f);
        [SerializeField] private Color _iceCrackColor = new Color(1f, 1f, 1f, 0.9f);
        [Tooltip("Ice block height over the tray floor, world units; it covers the sleeping buddies.")]
        [SerializeField] private float _iceHeight = 120f;
        [SerializeField] private Color _iceBadgeColor = new Color(0.16f, 0.45f, 0.78f, 1f);
        [SerializeField] private Color _iceBadgeRim = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private float _iceBadgeSize = 92f;
        [SerializeField] private TMP_FontAsset _iceFont;
        [SerializeField] private float _iceCountSize = 64f;
        [SerializeField] private int _iceShards = 10;

        [Header("Restricted Container (no-entry sign)")]
        [Tooltip("Diameter of the round sign standing at the container's opening, world units.")]
        [SerializeField] private float _signSize = 78f;
        [SerializeField] private Color _signRim = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private Color _signBar = new Color(1f, 1f, 1f, 1f);
        [Tooltip("How long one flash of the sign lasts when a group of its colour is kept out, seconds.")]
        [SerializeField] private float _signFlash = 0.18f;

        [Header("RV Slot (Squad Sort GDD 1.3)")]
        [Tooltip("The empty spare-container slot a rewarded ad opens: a pale, low tray at the level's spare position.")]
        [SerializeField] private Color _rvSlotFloor = new Color(0.98f, 0.94f, 0.86f, 1f);
        [SerializeField] private Color _rvSlotRail = new Color(0.86f, 0.78f, 0.66f, 1f);
        [SerializeField] private Color _rvBadgeColor = new Color(0.27f, 0.70f, 0.24f, 1f);
        [SerializeField] private Color _rvBadgeRim = new Color(1f, 1f, 1f, 1f);
        [SerializeField] private float _rvBadgeSize = 104f;
        [Tooltip("The badge breathes by this much so the free slot reads as something to tap.")]
        [SerializeField] private float _rvBadgePulse = 0.08f;

        [Header("Fit (world units)")]
        [SerializeField] private float _marginSide;
        [SerializeField] private float _marginTop;
        [SerializeField] private float _marginBottom;
        [Tooltip("Largest scale the fit may grow a small board to.")]
        [SerializeField] private float _maxFitScale = 1f;

        private readonly List<MeshRenderer> _plazaTiles = new List<MeshRenderer>();
        private readonly Dictionary<int, TubeParts> _tubes = new Dictionary<int, TubeParts>();
        private readonly Dictionary<int, BuddyView> _buddies = new Dictionary<int, BuddyView>();
        private readonly List<Vector2Int> _occupiedCells = new List<Vector2Int>();
        private readonly List<GameObject> _plazaPieces = new List<GameObject>();
        private readonly HashSet<Vector2Int> _plazaCells = new HashSet<Vector2Int>();
        private readonly HashSet<(Vector2Int Cell, Vector2Int Side)> _ports = new HashSet<(Vector2Int Cell, Vector2Int Side)>();
        private Transform _rims;
        private Quaternion _buddyTurn = Quaternion.identity;
        private Vector3 _buddyShift;
        private MotionHandle _flash;

        /// <summary>Raised with the buddy id when the player taps a buddy.</summary>
        public event Action<int> BuddyTapped;

        /// <summary>Raised with the tube id when the player taps a tube's tray (empty space in it included).</summary>
        public event Action<int> TubeTapped;

        /// <summary>Raised with the grid cell when the player taps a plaza tile.</summary>
        public event Action<Vector2Int> CellTapped;

        /// <summary>Raised when the player taps the RV Slot (the empty spare-container slot).</summary>
        public event Action RvSlotTapped;

        private Transform _rvSlot;
        private MotionHandle _rvPulse;

        private void Awake()
        {
            _content.localRotation = Quaternion.Euler(-(90f - _tiltDegrees), 0f, 0f);

            // An upright buddy turns back toward the camera and is centred on its cell rather than standing at it.
            _buddyTurn = Quaternion.Euler(_buddyUpright * (90f - _tiltDegrees), 0f, 0f);
            float height = _buddy.Body.y + _buddy.Foot.y * 0.55f;
            Vector3 towardCamera = Quaternion.Inverse(_content.localRotation) * Vector3.back;
            _buddyShift = _buddyTurn * new Vector3(0f, -height * 0.5f * _buddyUpright, 0f) + towardCamera * _buddyLift;
            if (_ground != null) BoardPiece.SetColor(_ground, _groundColor);
        }

        // ------------------------------------------------------------------ layout

        /// <summary>Remove everything the board drew; the ground stays.</summary>
        public void Clear()
        {
            _flash.TryCancel();
            HideRvSlot();
            foreach (GameObject p in _plazaPieces) Destroy(p);
            if (_rims != null) Destroy(_rims.gameObject);
            _rims = null;
            _plazaPieces.Clear();
            _plazaCells.Clear();
            _ports.Clear();
            foreach (TubeParts t in _tubes.Values) Destroy(t.Root.gameObject);
            foreach (BuddyView b in _buddies.Values)
                if (b != null) Destroy(b.gameObject);
            _plazaTiles.Clear();
            _tubes.Clear();
            _buddies.Clear();
            _occupiedCells.Clear();
            _content.localScale = Vector3.one;
            _content.localPosition = Vector3.zero;
        }

        /// <summary>
        /// Cover <paramref name="worldRect"/> (the device's full visible area) with the ground, behind the
        /// board. A textured ground keeps its picture's aspect and crops the overflow, never stretches.
        /// </summary>
        public void SetGroundRect(Rect worldRect)
        {
            if (_ground == null) return;
            float w = worldRect.width;
            float h = worldRect.height;
            Texture tex = _ground.sharedMaterial != null ? _ground.sharedMaterial.mainTexture : null;
            if (tex != null && tex.height > 0)
            {
                float aspect = (float)tex.width / tex.height;
                if (w / h > aspect) h = w / aspect;
                else w = h * aspect;
            }

            Transform g = _ground.transform;
            g.position = new Vector3(worldRect.center.x, worldRect.center.y, _groundDepth);
            g.localScale = new Vector3(w, h, 1f);
        }

        /// <summary>
        /// Centre the board's on-screen footprint in <paramref name="safeRect"/> less the HUD margins,
        /// shrinking it (never enlarging) if it does not fit.
        /// </summary>
        public void FitInto(Rect safeRect)
        {
            if (_occupiedCells.Count == 0) return;
            var target = Rect.MinMaxRect(
                safeRect.xMin + _marginSide,
                safeRect.yMin + _marginBottom,
                safeRect.xMax - _marginSide,
                safeRect.yMax - _marginTop);

            // Project the occupied cells' corners and a standing buddy's head through the tilt.
            Quaternion tilt = _content.localRotation;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            float h = _pitch * 0.5f;
            foreach (Vector2Int c in _occupiedCells)
            {
                Vector3 p = CellToLocal(c);
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector3 local = p + new Vector3(corner % 2 == 0 ? -h : h, corner < 2 ? 0f : _buddy.Body.y, corner < 2 ? -h : h);
                    Vector3 s = tilt * local;
                    min = Vector2.Min(min, s);
                    max = Vector2.Max(max, s);
                }
            }

            Vector2 size = max - min;
            float scale = Mathf.Min(Mathf.Max(1f, _maxFitScale), target.width / size.x, target.height / size.y);
            Vector2 centre = (min + max) * 0.5f * scale;
            _content.localScale = new Vector3(scale, scale, scale);
            _content.position = new Vector3(target.center.x - centre.x, target.center.y - centre.y, _content.position.z);
        }

        public void AddPlazaCell(Vector2Int cell)
        {
            Vector3 at = CellToLocal(cell);
            float w = _pitch * _tileFill;
            MeshRenderer tile;
            if (_cellModel != null)
            {
                GameObject model = SpawnModel(_cellModel, _content, at, Vector3.one * (_pitch / _modelCellSize));
                _plazaPieces.Add(model);
                tile = model.GetComponentInChildren<MeshRenderer>();
            }
            else
            {
                MeshRenderer bed = BoardPiece.Create($"Plaza Bed {cell}", _content, _lit, new Vector3(_pitch, _trayFloor, _pitch), 1f,
                    at + new Vector3(0f, -BedTop - _trayFloor * 0.5f, 0f), _plazaFloorColor);
                tile = BoardPiece.Create($"Plaza {cell}", _content, _lit, new Vector3(w, _tileThickness, w), _tileThickness * 0.5f,
                    at + new Vector3(0f, -_tileThickness * 0.5f, 0f), _tileColor);
                _plazaPieces.Add(bed.gameObject);
                _plazaPieces.Add(tile.gameObject);
            }
            TapTarget tap = TapTarget.Create($"Plaza Hit {cell}", _content, at, OnScreen(new Vector2(_pitch, _pitch)));
            tap.Tapped += () => CellTapped?.Invoke(cell);
            _plazaPieces.Add(tap.gameObject);
            _plazaTiles.Add(tile);
            _plazaCells.Add(cell);
            _occupiedCells.Add(cell);
            RebuildRims();
        }

        /// <summary>
        /// A tube of <paramref name="capacity"/> slots whose mouth is <paramref name="mouth"/> and which
        /// runs one cell per slot along <paramref name="towardClosed"/> (a unit grid step).
        /// </summary>
        public void AddTube(int tube, Vector2Int mouth, Vector2Int towardClosed, int capacity)
        {
            var root = new GameObject($"Tube {tube}").transform;
            root.gameObject.layer = gameObject.layer;
            root.SetParent(_content, false);

            Vector2Int closed = mouth + towardClosed * (capacity - 1);
            Vector3 a = CellToLocal(mouth);
            Vector3 b = CellToLocal(closed);
            root.localPosition = (a + b) * 0.5f;
            bool alongX = towardClosed.x != 0;
            float length = (capacity - 1) * _pitch + _pitch + 2f * _trayPad;
            float width = _pitch + 2f * _trayWall;

            // Local frame of the tray: +Z runs from mouth to closed end.
            var frame = new GameObject("Frame").transform;
            frame.gameObject.layer = root.gameObject.layer;
            frame.SetParent(root, false);
            Vector3 dir = (b - a).sqrMagnitude > 0f ? (b - a).normalized : new Vector3(alongX ? 1f : 0f, 0f, alongX ? 0f : 1f);
            frame.localRotation = Quaternion.LookRotation(dir, Vector3.up);

            if (_queueModel != null)
            {
                GameObject tray = SpawnModel(_queueModel, frame, new Vector3(0f, -_pitch / _modelCellSize * 0.04f, 0f),
                    new Vector3(width / 1.28f, _pitch / _modelCellSize, length / 4.6f));
                tray.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            else
            {
                BoardPiece.Create("Floor", frame, _lit, new Vector3(width, _trayFloor, length), _trayFloor * 0.5f, new Vector3(0f, -_trayFloor * 0.5f, 0f), _trayColor);
                float wallY = _trayWallHeight * 0.5f;
                float side = (width - _trayWall) * 0.5f;
                BoardPiece.Create("Wall L", frame, _lit, new Vector3(_trayWall, _trayWallHeight, length), _trayWall * 0.5f, new Vector3(-side, wallY, 0f), _trayWallColor);
                BoardPiece.Create("Wall R", frame, _lit, new Vector3(_trayWall, _trayWallHeight, length), _trayWall * 0.5f, new Vector3(side, wallY, 0f), _trayWallColor);
                BoardPiece.Create("Wall End", frame, _lit, new Vector3(width, _trayWallHeight, _trayWall), _trayWall * 0.5f, new Vector3(0f, wallY, (length - _trayWall) * 0.5f), _trayWallColor);
                float tipZ = -length * 0.5f + _mouthTipLength * 0.5f - 0.5f;
                var tip = new Vector3(_trayWall + 1f, _trayWallHeight + 1f, _mouthTipLength);
                BoardPiece.Create("Tip L", frame, _lit, tip, _trayWall * 0.5f, new Vector3(-side, wallY, tipZ), _trayMouthColor);
                BoardPiece.Create("Tip R", frame, _lit, tip, _trayWall * 0.5f, new Vector3(side, wallY, tipZ), _trayMouthColor);

            }
            TapTarget tap = TapTarget.Create("Hit", root, Vector3.zero, OnScreen(alongX ? new Vector2(length, width) : new Vector2(width, length)));
            tap.Tapped += () => TubeTapped?.Invoke(tube);

            for (int i = 0; i < capacity; i++) _occupiedCells.Add(mouth + towardClosed * i);
            Vector2Int port = mouth - towardClosed;
            if (_plazaCells.Contains(port))
            {
                _ports.Add((port, towardClosed));
                RebuildRims();
            }
            _tubes[tube] = new TubeParts(root, frame, width, length);
        }

        /// <summary>Cover the tube with a closed house of colour <paramref name="colorId"/>.</summary>
        public void SetTubeHouse(int tube, int colorId)
        {
            if (!_tubes.TryGetValue(tube, out TubeParts t) || t.House != null) return;
            var house = new GameObject("House").transform;
            house.gameObject.layer = t.Frame.gameObject.layer;
            house.SetParent(t.Frame, false);
            Color wall = _look.SquadColor(colorId);
            if (_houseModel != null)
            {
                // Sits exactly where the tray model does, turned so the door faces the tube's mouth.
                GameObject model = SpawnModel(_houseModel, house, new Vector3(0f, -_pitch / _modelCellSize * 0.04f, 0f),
                    new Vector3(t.Width / 1.28f, _pitch / _modelCellSize, t.Length / 4.6f));
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                TintHouse(model, wall);
                t.House = house.gameObject;
                return;
            }
            float w = t.Width;
            float len = t.Length;
            BoardPiece.Create("Walls", house, _lit, new Vector3(w, _houseHeight, len), _trayWall, new Vector3(0f, _houseHeight * 0.5f, 0f), wall);
            var roof = BoardPiece.Create("Roof", house, _lit, new Vector3(w * 0.72f, w * 0.72f, len + _trayWall), _trayWall, new Vector3(0f, _houseHeight, 0f), Color.Lerp(wall, _roofColor, _roofColor.a));
            roof.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            float door = _pitch * 0.42f;
            BoardPiece.Create("Door", house, _lit, new Vector3(door, door * 1.3f, _trayWall), _trayWall * 0.4f,
                new Vector3(0f, door * 0.65f, -len * 0.5f - _trayWall * 0.3f), _doorColor);
            t.House = house.gameObject;
        }

        /// <summary>Lift the house off after <paramref name="delay"/> seconds (the squad that opens it clearing): the tube is an
        /// ordinary open tube again.</summary>
        public void SetTubeOpen(int tube, float delay = 0f)
        {
            if (!_tubes.TryGetValue(tube, out TubeParts t) || t.House == null) return;
            GameObject house = t.House;
            t.House = null;
            Transform tr = house.transform;
            // Squad Sort GDD 3.3: the roof disappears first, then the walls lift away. The authored model names its roof
            // "Roof"; the placeholder house's is "Roof" too.
            Transform roof = FindChild(tr, "Roof");
            float roofTime = roof != null ? MotionTokens.TubeFade * 0.6f : 0f;
            if (roof != null)
            {
                Vector3 roofScale = roof.localScale, roofAt = roof.localPosition;
                LMotion.Create(0f, 1f, roofTime).WithDelay(delay).WithEase(Ease.InBack)
                    .WithOnComplete(() => { if (roof != null) roof.gameObject.SetActive(false); })
                    .Bind(k =>
                    {
                        if (roof == null) return;
                        roof.localScale = roofScale * (1f - k);
                        roof.localPosition = roofAt + Vector3.up * (k * 0.5f);   // a little rise, in the roof's own units
                    });
            }
            LMotion.Create(0f, 1f, MotionTokens.TubeFade)
                .WithDelay(delay + roofTime)
                .WithOnComplete(() =>
                {
                    if (house != null) Destroy(house);
                })
                .Bind(k =>
                {
                    if (tr == null) return;
                    tr.localPosition = new Vector3(0f, k * _houseHeight, 0f);
                    tr.localScale = Vector3.one * (1f - k);
                });
        }

        // ------------------------------------------------------------------ Locked Container (Squad Sort GDD 1.4, 3.3)

        /// <summary>
        /// Show the tube frozen with <paramref name="count"/> squads still to clear: a light-blue ice block over the tray, the
        /// buddies showing through, and a counter badge on top. A lower count cracks the ice one stage more once
        /// <paramref name="delay"/> has passed (right after the squad that dropped it); 0 shatters it and the tube is open.
        /// </summary>
        public void SetTubeIce(int tube, int count, float delay = 0f)
        {
            if (!_tubes.TryGetValue(tube, out TubeParts t)) return;
            if (t.Ice == null)
            {
                if (count > 0) t.Ice = BuildIce(t, count);
                return;
            }

            IceParts ice = t.Ice;
            if (count == ice.Shown) return;
            ice.Shown = count;
            if (count <= 0) t.Ice = null;
            LMotion.Create(0f, 1f, Mathf.Max(0.01f, delay))
                .WithOnComplete(() =>
                {
                    if (count <= 0) Shatter(t, ice);
                    else Crack(ice, count);
                })
                .RunWithoutBinding();
        }

        private IceParts BuildIce(TubeParts t, int count)
        {
            var ice = new IceParts { Start = count, Shown = count };
            ice.Root = new GameObject("Ice").transform;
            ice.Root.gameObject.layer = t.Frame.gameObject.layer;
            ice.Root.SetParent(t.Frame, false);
            Material glass = _iceMaterial != null ? _iceMaterial : _lit;
            float w = t.Width + _trayWall;
            float len = t.Length + _trayWall;
            MeshRenderer block = BoardPiece.Create("Block", ice.Root, glass, new Vector3(w, _iceHeight, len), _trayWall * 1.5f,
                new Vector3(0f, _iceHeight * 0.5f, 0f), _iceColor);
            block.sortingOrder = 1;   // over the buddies inside, which show through
            MeshRenderer frost = BoardPiece.Create("Frost", ice.Root, glass, new Vector3(w * 0.9f, 4f, len * 0.94f), 2f,
                new Vector3(0f, _iceHeight + 1f, 0f), _iceFrostColor);
            frost.sortingOrder = 2;

            // Crack lines across the top, shown one stage per squad cleared.
            int lines = Mathf.Max(2, Mathf.Min(6, count * 2));
            for (int i = 0; i < lines; i++)
            {
                float z = Mathf.Lerp(-len * 0.38f, len * 0.38f, (i + 0.5f) / lines);
                MeshRenderer crack = BoardPiece.Create($"Crack {i}", ice.Root, glass, new Vector3(w * 0.7f, 2f, 5f), 1f,
                    new Vector3((i % 2 == 0 ? -1f : 1f) * w * 0.08f, _iceHeight + 1f, z), _iceCrackColor);
                crack.transform.localRotation = Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * (24f + 11f * (i % 3)), 0f);
                crack.sortingOrder = 2;
                crack.gameObject.SetActive(false);
                ice.Cracks.Add(crack);
            }

            // The counter badge stands square to the camera at the closed end, so it covers no buddy's face.
            ice.Badge = new GameObject("Badge").transform;
            ice.Badge.gameObject.layer = ice.Root.gameObject.layer;
            ice.Badge.SetParent(ice.Root, false);
            ice.Badge.localPosition = new Vector3(0f, _iceHeight, len * 0.5f);
            ice.Badge.rotation = Quaternion.identity;
            // round: a sphere flattened toward the camera
            MeshRenderer rim = BoardPiece.Create("Rim", ice.Badge, _lit, Vector3.one * _iceBadgeSize, _iceBadgeSize * 0.5f,
                new Vector3(0f, 0f, 4f), _iceBadgeRim);
            rim.transform.localScale = new Vector3(1f, 1f, 0.12f);
            MeshRenderer disc = BoardPiece.Create("Disc", ice.Badge, _lit, Vector3.one * (_iceBadgeSize * 0.82f), _iceBadgeSize * 0.41f,
                Vector3.zero, _iceBadgeColor);
            disc.transform.localScale = new Vector3(1f, 1f, 0.12f);
            rim.sortingOrder = 3;
            disc.sortingOrder = 3;
            var text = new GameObject("Count", typeof(RectTransform)).AddComponent<TextMeshPro>();
            text.gameObject.layer = ice.Badge.gameObject.layer;
            text.transform.SetParent(ice.Badge, false);
            text.transform.localPosition = new Vector3(0f, 0f, -6f);
            text.rectTransform.sizeDelta = new Vector2(_iceBadgeSize, _iceBadgeSize);
            if (_iceFont != null) text.font = _iceFont;
            text.isOrthographic = true;
            text.fontSize = _iceCountSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.sortingOrder = 4;
            text.text = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ice.Count = text;
            return ice;
        }

        // one stage more: the number ticks down with a punch and the next crack lines show
        private void Crack(IceParts ice, int count)
        {
            if (ice.Root == null) return;
            ice.Count.text = count.ToString(System.Globalization.CultureInfo.InvariantCulture);
            float broken = 1f - (float)count / Mathf.Max(1, ice.Start);
            int show = Mathf.CeilToInt(broken * ice.Cracks.Count);
            for (int i = 0; i < ice.Cracks.Count; i++) ice.Cracks[i].gameObject.SetActive(i < show);
            Transform badge = ice.Badge;
            LMotion.Create(1.35f, 1f, MotionTokens.CelebratePop).WithEase(Ease.OutBack)
                .Bind(k => { if (badge != null) badge.localScale = Vector3.one * k; });
        }

        // at 0 the ice bursts into shards that fly off and fade; the tube under it is an ordinary tube again
        private void Shatter(TubeParts t, IceParts ice)
        {
            if (ice.Root == null || t.Frame == null) return;
            Material glass = _iceMaterial != null ? _iceMaterial : _lit;
            var size = new Vector3(t.Width, _iceHeight, t.Length);
            var rnd = new System.Random(ice.Root.GetInstanceID());
            Destroy(ice.Root.gameObject);
            const float fly = 0.45f;
            for (int i = 0; i < _iceShards; i++)
            {
                float s = _pitch * (0.18f + 0.14f * (float)rnd.NextDouble());
                var from = new Vector3(((float)rnd.NextDouble() - 0.5f) * size.x, size.y * (0.3f + 0.6f * (float)rnd.NextDouble()),
                    ((float)rnd.NextDouble() - 0.5f) * size.z);
                MeshRenderer shard = BoardPiece.Create($"Shard {i}", t.Frame, glass, new Vector3(s, s * 0.7f, s), s * 0.2f, from, _iceColor);
                shard.sortingOrder = 1;
                Transform tr = shard.transform;
                Quaternion spin = Quaternion.Euler(rnd.Next(360), rnd.Next(360), rnd.Next(360));
                Vector3 to = from + new Vector3(from.x * 1.6f, _iceHeight * 1.4f, from.z * 0.6f);
                LMotion.Create(0f, 1f, fly).WithEase(Ease.OutQuad)
                    .WithOnComplete(() => { if (tr != null) Destroy(tr.gameObject); })
                    .Bind(k =>
                    {
                        if (tr == null) return;
                        tr.localPosition = Vector3.Lerp(from, to, k);
                        tr.localRotation = spin * Quaternion.Euler(k * 220f, k * 140f, 0f);
                        tr.localScale = Vector3.one * (1f - k);
                    });
            }
        }

        // ------------------------------------------------------------------ Restricted Container (Squad Sort GDD 1.4, 3.3)

        /// <summary>
        /// Stand a round no-entry sign in colour <paramref name="colorId"/> at the tube's opening: buddies of that colour can
        /// never walk in. The sign sits on the rim, square to the camera, so the tube itself still reads as open.
        /// </summary>
        public void SetTubeSign(int tube, int colorId)
        {
            if (!_tubes.TryGetValue(tube, out TubeParts t) || t.Sign != null) return;
            var sign = new GameObject("Sign").transform;
            sign.gameObject.layer = t.Frame.gameObject.layer;
            sign.SetParent(t.Frame, false);
            sign.localPosition = new Vector3(0f, _trayWallHeight + _signSize * 0.25f, -t.Length * 0.5f);   // centred on the opening
            sign.rotation = Quaternion.identity;
            // Toward the orthographic camera: the same spot on screen, but in front of a house model over the tube.
            sign.position += Vector3.back * (_houseHeight * 2f * _content.lossyScale.z);
            Color face = _look.SquadColor(colorId);

            // round: spheres flattened toward the camera
            MeshRenderer rim = BoardPiece.Create("Rim", sign, _lit, Vector3.one * _signSize, _signSize * 0.5f, new Vector3(0f, 0f, 4f), _signRim);
            rim.transform.localScale = new Vector3(1f, 1f, 0.12f);
            MeshRenderer disc = BoardPiece.Create("Face", sign, _lit, Vector3.one * (_signSize * 0.8f), _signSize * 0.4f, Vector3.zero, face);
            disc.transform.localScale = new Vector3(1f, 1f, 0.12f);
            MeshRenderer bar = BoardPiece.Create("Bar", sign, _lit, new Vector3(_signSize * 0.56f, _signSize * 0.16f, 4f), _signSize * 0.06f,
                new Vector3(0f, 0f, -6f), _signBar);
            foreach (MeshRenderer r in new[] { rim, disc, bar }) r.sortingOrder = 3;
            t.Sign = sign;
            t.SignFace = disc;
            t.SignColor = face;
        }

        /// <summary>The sign kept a group of its colour out: it flashes and gives a little shake, twice.</summary>
        public void FlashTubeSign(int tube)
        {
            if (!_tubes.TryGetValue(tube, out TubeParts t) || t.Sign == null) return;
            Transform sign = t.Sign;
            MeshRenderer face = t.SignFace;
            Color rest = t.SignColor;
            Color hot = Color.Lerp(rest, Color.white, 0.65f);
            LMotion.Create(0f, 2f, _signFlash * 2f)
                .WithOnComplete(() =>
                {
                    if (sign == null) return;
                    sign.localScale = Vector3.one;
                    BoardPiece.SetColor(face, rest);
                })
                .Bind(k =>
                {
                    if (sign == null) return;
                    float pulse = Mathf.Sin(Mathf.Repeat(k, 1f) * Mathf.PI);   // 0 → 1 → 0, twice
                    sign.localScale = Vector3.one * (1f + 0.22f * pulse);
                    sign.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 4f) * 10f * pulse);
                    BoardPiece.SetColor(face, Color.Lerp(rest, hot, pulse));
                });
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // ------------------------------------------------------------------ RV Slot (Squad Sort GDD 1.3)

        /// <summary>
        /// Draw the empty slot where a rewarded ad adds one container: a pale, low tray at the spare position with a green
        /// play badge that breathes. Its cells count toward the board's footprint, so the board does not move when the
        /// container arrives. Tapping it raises <see cref="RvSlotTapped"/>.
        /// </summary>
        public void ShowRvSlot(Vector2Int mouth, Vector2Int towardClosed, int capacity)
        {
            HideRvSlot();
            var root = new GameObject("RV Slot").transform;
            root.gameObject.layer = gameObject.layer;
            root.SetParent(_content, false);

            Vector2Int closed = mouth + towardClosed * (capacity - 1);
            Vector3 a = CellToLocal(mouth);
            Vector3 b = CellToLocal(closed);
            root.localPosition = (a + b) * 0.5f;
            bool alongX = towardClosed.x != 0;
            float length = (capacity - 1) * _pitch + _pitch + 2f * _trayPad;
            float width = _pitch + 2f * _trayWall;

            var frame = new GameObject("Frame").transform;
            frame.gameObject.layer = root.gameObject.layer;
            frame.SetParent(root, false);
            Vector3 dir = (b - a).sqrMagnitude > 0f ? (b - a).normalized : new Vector3(alongX ? 1f : 0f, 0f, alongX ? 0f : 1f);
            frame.localRotation = Quaternion.LookRotation(dir, Vector3.up);

            // a low outline of the tray it will become: floor and knee-high rails, no mouth tips
            float rail = _trayWallHeight * 0.35f;
            float side = (width - _trayWall) * 0.5f;
            BoardPiece.Create("Floor", frame, _lit, new Vector3(width, _trayFloor, length), _trayFloor * 0.5f,
                new Vector3(0f, -_trayFloor * 0.5f, 0f), _rvSlotFloor);
            BoardPiece.Create("Rail L", frame, _lit, new Vector3(_trayWall, rail, length), _trayWall * 0.5f, new Vector3(-side, rail * 0.5f, 0f), _rvSlotRail);
            BoardPiece.Create("Rail R", frame, _lit, new Vector3(_trayWall, rail, length), _trayWall * 0.5f, new Vector3(side, rail * 0.5f, 0f), _rvSlotRail);
            BoardPiece.Create("Rail End", frame, _lit, new Vector3(width, rail, _trayWall), _trayWall * 0.5f,
                new Vector3(0f, rail * 0.5f, (length - _trayWall) * 0.5f), _rvSlotRail);

            // the play badge stands square to the camera in the middle of the slot
            var badge = new GameObject("Badge").transform;
            badge.gameObject.layer = root.gameObject.layer;
            badge.SetParent(root, false);
            badge.localPosition = new Vector3(0f, _rvBadgeSize * 0.5f, 0f);
            badge.rotation = Quaternion.identity;
            MeshRenderer rim = BoardPiece.Create("Rim", badge, _lit, Vector3.one * _rvBadgeSize, _rvBadgeSize * 0.5f, new Vector3(0f, 0f, 4f), _rvBadgeRim);
            rim.transform.localScale = new Vector3(1f, 1f, 0.12f);
            MeshRenderer disc = BoardPiece.Create("Disc", badge, _lit, Vector3.one * (_rvBadgeSize * 0.84f), _rvBadgeSize * 0.42f, Vector3.zero, _rvBadgeColor);
            disc.transform.localScale = new Vector3(1f, 1f, 0.12f);
            MeshRenderer play = PlayTriangle(badge, _rvBadgeSize * 0.42f, _rvBadgeRim);
            foreach (MeshRenderer r in new[] { rim, disc, play }) r.sortingOrder = 3;
            _rvPulse = LMotion.Create(1f, 1f + _rvBadgePulse, 0.6f).WithEase(Ease.InOutSine).WithLoops(-1, LoopType.Yoyo)
                .Bind(k => { if (badge != null) badge.localScale = Vector3.one * k; });

            TapTarget tap = TapTarget.Create("Hit", root, Vector3.zero, OnScreen(alongX ? new Vector2(length, width) : new Vector2(width, length)));
            tap.Tapped += () => RvSlotTapped?.Invoke();
            for (int i = 0; i < capacity; i++) _occupiedCells.Add(mouth + towardClosed * i);
            _rvSlot = root;
        }

        /// <summary>Take the RV Slot away (the container arrived, or the level is over).</summary>
        public void HideRvSlot()
        {
            _rvPulse.TryCancel();
            if (_rvSlot != null) Destroy(_rvSlot.gameObject);
            _rvSlot = null;
        }

        // a flat play triangle facing the camera, pointing right, centred on its parent
        private MeshRenderer PlayTriangle(Transform parent, float size, Color color)
        {
            var go = new GameObject("Play");
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, -8f);
            float h = size * 0.5f, w = size * 0.866f;
            var mesh = new Mesh { name = "Play" };
            mesh.vertices = new[] { new Vector3(-w * 0.4f, h, 0f), new Vector3(w * 0.6f, 0f, 0f), new Vector3(-w * 0.4f, -h, 0f) };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _lit;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            BoardPiece.SetColor(renderer, color);
            return renderer;
        }

        /// <summary>Shrink the tube away after <paramref name="delay"/> seconds.</summary>
        public void RemoveTube(int tube, float delay)
        {
            if (!_tubes.TryGetValue(tube, out TubeParts t)) return;
            _tubes.Remove(tube);
            Transform root = t.Root;
            LMotion.Create(1f, 0f, MotionTokens.TubeFade)
                .WithDelay(delay)
                .WithOnComplete(() =>
                {
                    if (root != null) Destroy(root.gameObject);
                })
                .Bind(k =>
                {
                    if (root != null) root.localScale = new Vector3(k, k, k);
                });
        }

        // ------------------------------------------------------------------ buddies

        public void AddBuddy(int id, Vector2Int cell, int colorId, bool hidden, bool awake)
        {
            var go = new GameObject($"Buddy {id}");
            go.layer = gameObject.layer;
            go.transform.SetParent(_content, false);
            BuddyView b = go.AddComponent<BuddyView>();
            b.Build(_buddy, _lit);
            b.SetModel(_look.BuddyModel(colorId), _look.HiddenBuddyModel, _characterScale);
            ApplyDuckArt(b, colorId);
            b.Bind(id);
            b.SetTint(hidden ? _look.HiddenBuddy : _look.SquadColor(colorId), animate: false);
            b.SetHidden(hidden);
            b.SetAwake(awake);
            go.transform.localRotation = _buddyTurn;
            b.PlaceAt(BuddyAt(cell));
            b.Tapped += OnBuddyTapped;
            _buddies[id] = b;
        }

        /// <summary>Show the buddy's real colour (a hidden buddy reaching the front of its tube).</summary>
        public void RevealBuddy(int id, int colorId)
        {
            if (!_buddies.TryGetValue(id, out BuddyView b)) return;
            b.SetModel(_look.BuddyModel(colorId), _look.HiddenBuddyModel, _characterScale);
            ApplyDuckArt(b, colorId);
            b.SetHidden(false);
            b.SetTint(_look.SquadColor(colorId), animate: true);
        }

        private void ApplyDuckArt(BuddyView buddy, int colorId)
        {
            var data = _duckVariants != null && colorId >= 0 && colorId < _duckVariants.Length
                ? _duckVariants[colorId] : null;
            if (data == null && colorId == _duckSpineColorId) data = _duckSpine;
            if (data != null) buddy.SetSpine(data, _duckSpineScale, _duckSpineDepth);
            else if (_duckPaletteBase != null)
                buddy.SetSpine(_duckPaletteBase, _duckSpineScale, _duckSpineDepth, _look.SquadColor(colorId));
        }

        public void SetBuddyAwake(int id, bool awake)
        {
            if (_buddies.TryGetValue(id, out BuddyView b)) b.SetAwake(awake);
        }

        public float MoveBuddy(int id, IReadOnlyList<Vector2Int> route, float delay, Action arrived)
        {
            if (!_buddies.TryGetValue(id, out BuddyView b))
            {
                arrived?.Invoke();
                return 0f;
            }
            var points = new Vector3[route.Count];
            for (int i = 0; i < route.Count; i++) points[i] = BuddyAt(route[i]);
            return b.MoveAlong(points, delay, arrived);
        }

        /// <summary>Snap a buddy to a cell with no animation (undo, restore).</summary>
        public void PlaceBuddy(int id, Vector2Int cell)
        {
            if (_buddies.TryGetValue(id, out BuddyView b)) b.PlaceAt(BuddyAt(cell));
        }

        /// <summary>A single buddy's "can't go there" shake.</summary>
        public void WinceBuddy(int id)
        {
            if (_buddies.TryGetValue(id, out BuddyView b)) b.Wince();
        }

        /// <summary>Lift (picked up) or set down a buddy.</summary>
        public void SetBuddySelected(int id, bool selected)
        {
            if (_buddies.TryGetValue(id, out BuddyView b)) b.SetSelected(selected);
        }

        public void CelebrateAndRemoveBuddy(int id, float delay)
        {
            if (!_buddies.TryGetValue(id, out BuddyView b)) return;
            _buddies.Remove(id);
            b.Tapped -= OnBuddyTapped;
            b.CelebrateAndRemove(delay);
        }

        /// <summary>The "no room" reaction: the plaza flashes and, if given, that buddy winces.</summary>
        public void PlayRejected(int buddyId)
        {
            if (_buddies.TryGetValue(buddyId, out BuddyView b)) b.Wince();
            _flash.TryCancel();
            List<MeshRenderer> tiles = _plazaTiles;
            Color rest = _tileColor;
            Color hot = _rejectFlash;
            _flash = LMotion.Create(0f, 1f, MotionTokens.RejectFlash)
                .Bind(t =>
                {
                    Color c = Color.Lerp(hot, rest, t);
                    foreach (MeshRenderer r in tiles) BoardPiece.SetColor(r, c);
                });
        }

        // ------------------------------------------------------------------ internals

        private static readonly Vector2Int[] Sides = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        /// <summary>How far the plaza bed's top sits below the tiles' top (the tiles stand proud of it).</summary>
        private const float BedTop = 4f;

        /// <summary>
        /// Raise the rim along every plaza edge that faces neither another plaza cell nor a tube mouth.
        /// A segment runs past its ends only at an outside corner, so inside corners stay clean.
        /// </summary>
        private void RebuildRims()
        {
            if (_rims != null) Destroy(_rims.gameObject);
            _rims = new GameObject("Plaza Rim").transform;
            _rims.gameObject.layer = gameObject.layer;
            _rims.SetParent(_content, false);

            float bottom = -BedTop - _trayFloor;
            float height = _rimHeight - bottom;
            float half = _pitch * 0.5f;
            foreach (Vector2Int cell in _plazaCells)
            foreach (Vector2Int side in Sides)
            {
                if (_plazaCells.Contains(cell + side) || _ports.Contains((cell, side))) continue;

                var across = new Vector2Int(side.y, side.x); // perpendicular grid step
                float lo = Extends(cell, side, -across) ? _rimWidth : 0f;
                float hi = Extends(cell, side, across) ? _rimWidth : 0f;
                float length = _pitch + lo + hi;
                float shift = (hi - lo) * 0.5f;

                Vector3 outward = GridToLocalDir(side);
                Vector3 along = GridToLocalDir(across);
                Vector3 centre = CellToLocal(cell) + outward * (half + _rimWidth * 0.5f) + along * shift + new Vector3(0f, bottom + height * 0.5f, 0f);
                Vector3 size = side.x != 0 ? new Vector3(_rimWidth, height, length) : new Vector3(length, height, _rimWidth);
                if (_edgeModel != null)
                {
                    GameObject edge = SpawnModel(_edgeModel, _rims,
                        centre + new Vector3(0f, -height * 0.5f, 0f),
                        new Vector3(length / 1.15f, height / 0.26f, _rimWidth / 0.12f));
                    edge.transform.localRotation = Quaternion.LookRotation(outward, Vector3.up);
                }
                else BoardPiece.Create("Rim", _rims, _lit, size, _rimWidth * 0.5f, centre, _rimColor);
            }
        }

        /// <summary>An edge's rim reaches over the corner only when that corner is an outside one.</summary>
        private bool Extends(Vector2Int cell, Vector2Int side, Vector2Int across)
            => !_plazaCells.Contains(cell + across) && !_plazaCells.Contains(cell + across + side);

        private GameObject SpawnModel(GameObject prefab, Transform parent, Vector3 position, Vector3 scale)
        {
            GameObject model = Instantiate(prefab, parent, false);
            model.transform.localPosition = position;
            model.transform.localScale = scale;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            return model;
        }

        private const string HouseTintPrefix = "M_purple_";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>
        /// Recolour the house model's purple materials to <paramref name="color"/>, keeping the artist's shading: each
        /// material's saturation and brightness relative to the roof (the reference purple) carry over to the new hue.
        /// </summary>
        private static void TintHouse(GameObject model, Color color)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            Color roof = Color.white;
            foreach (Renderer r in renderers)
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.name == HouseTintPrefix + "roof") roof = m.GetColor(BaseColorId);
            Color.RGBToHSV(roof, out _, out float roofS, out float roofV);
            Color.RGBToHSV(color, out float h, out float s, out float v);

            var block = new MaterialPropertyBlock();
            foreach (Renderer r in renderers)
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith(HouseTintPrefix, StringComparison.Ordinal)) continue;
                    Color.RGBToHSV(mats[i].GetColor(BaseColorId), out _, out float ms, out float mv);
                    float ns = roofS > 0f ? Mathf.Clamp01(s * ms / roofS) : s;
                    float nv = roofV > 0f ? Mathf.Clamp01(v * mv / roofV) : v;
                    r.GetPropertyBlock(block, i);
                    block.SetColor(BaseColorId, Color.HSVToRGB(h, ns, nv));
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        private static Vector3 GridToLocalDir(Vector2Int step) => new Vector3(step.x, 0f, -step.y);

        /// <summary>Grid → board plane. Grid Y grows downward on screen, which is toward the camera (−Z).</summary>
        private Vector3 CellToLocal(Vector2Int cell) => new Vector3(cell.x * _pitch, 0f, -cell.y * _pitch);

        /// <summary>On-screen size of a board-plane footprint (x across, y along the grid's depth).</summary>
        private Vector2 OnScreen(Vector2 footprint) => new Vector2(footprint.x, footprint.y * Mathf.Cos(_tiltDegrees * Mathf.Deg2Rad));

        private Vector3 BuddyAt(Vector2Int cell) => CellToLocal(cell) + _buddyShift;

        private void OnBuddyTapped(int id) => BuddyTapped?.Invoke(id);

        private void OnDestroy()
        {
            _flash.TryCancel();
            _rvPulse.TryCancel();
        }

        private sealed class TubeParts
        {
            public TubeParts(Transform root, Transform frame, float width, float length)
            {
                Root = root;
                Frame = frame;
                Width = width;
                Length = length;
            }

            public Transform Root { get; }
            public Transform Frame { get; }
            public float Width { get; }
            public float Length { get; }
            public GameObject House { get; set; }
            public IceParts Ice { get; set; }
            public Transform Sign { get; set; }
            public MeshRenderer SignFace { get; set; }
            public Color SignColor { get; set; }
        }

        private sealed class IceParts
        {
            public Transform Root;
            public Transform Badge;
            public TextMeshPro Count;
            public readonly List<MeshRenderer> Cracks = new List<MeshRenderer>();
            public int Start;
            public int Shown;
        }
    }

    /// <summary>
    /// Builds and caches rounded-box meshes — the one shape every placeholder board piece is made of
    /// (buddy bodies, tiles, tube walls, houses). Centred on the origin; <c>size</c> is the full extent.
    /// </summary>
    public static class RoundedBoxMesh
    {
        private static readonly Dictionary<Vector4, Mesh> Cache = new Dictionary<Vector4, Mesh>();

        /// <param name="size">Full width, height, depth.</param>
        /// <param name="radius">Corner radius, clamped to half the smallest side.</param>
        public static Mesh Get(Vector3 size, float radius)
        {
            var key = new Vector4(size.x, size.y, size.z, radius);
            if (Cache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            Mesh mesh = Build(size, radius, 6);
            Cache[key] = mesh;
            return mesh;
        }

        private static Mesh Build(Vector3 size, float radius, int segments)
        {
            Vector3 half = size * 0.5f;
            float r = Mathf.Clamp(radius, 0f, Mathf.Min(half.x, Mathf.Min(half.y, half.z)));
            Vector3 inner = half - new Vector3(r, r, r);

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();

            // Six faces of a subdivided cube; every vertex is pushed onto the rounded surface.
            Vector3[] faceNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int n = segments * 2;
            foreach (Vector3 fn in faceNormals)
            {
                Vector3 u = new Vector3(fn.y, fn.z, fn.x);
                Vector3 v = Vector3.Cross(fn, u);
                int start = vertices.Count;
                for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = fn + u * (i * 2f / n - 1f) + v * (j * 2f / n - 1f); // on the unit cube
                    Vector3 onBox = Vector3.Scale(p, half);
                    Vector3 core = new Vector3(
                        Mathf.Clamp(onBox.x, -inner.x, inner.x),
                        Mathf.Clamp(onBox.y, -inner.y, inner.y),
                        Mathf.Clamp(onBox.z, -inner.z, inner.z));
                    Vector3 dir = onBox - core;
                    Vector3 normal = dir.sqrMagnitude > 1e-8f ? dir.normalized : fn;
                    vertices.Add(core + normal * r);
                    normals.Add(normal);
                }

                for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = start + j * (n + 1) + i;
                    int b = a + 1;
                    int c = a + n + 1;
                    int d = c + 1;
                    triangles.Add(a);
                    triangles.Add(c);
                    triangles.Add(b);
                    triangles.Add(b);
                    triangles.Add(c);
                    triangles.Add(d);
                }
            }

            var mesh = new Mesh { name = $"RoundedBox {size} r{r}" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>One coloured piece of placeholder geometry: a rounded box tinted through a property block.</summary>
    public static class BoardPiece
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static MaterialPropertyBlock _block;

        public static MeshRenderer Create(string name, Transform parent, Material material, Vector3 size, float radius, Vector3 localPosition, Color color)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.AddComponent<MeshFilter>().sharedMesh = RoundedBoxMesh.Get(size, radius);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            SetColor(renderer, color);
            return renderer;
        }

        public static void SetColor(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            _block ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(_block);
        }
    }
}
