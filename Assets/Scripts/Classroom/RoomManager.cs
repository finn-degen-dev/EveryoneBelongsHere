using EveryoneBelongsHere.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EveryoneBelongsHere.Classroom
{
    /// <summary>
    /// Manages switching cleanly between Class 7-2 ("classroom") and the
    /// scene-saved Teachers' Office ("office") in SampleScene.unity.
    /// </summary>
    public sealed class RoomManager : MonoBehaviour
    {
        public const string ClassroomId = "classroom";
        public const string OfficeId = "office";

        private static RoomManager _instance;
        public static RoomManager Instance => EnsureInstance();

        private GameObject _classroomRoot;
        private GameObject _classroomHotspots;
        private GameObject _classroomPointLight;
        private GameObject _windowGodrays;
        private GameObject _classroomDustMotes;
        private GameObject _chalkboardYumaName;
        private ChalkboardWriteAnimator _chalkboardAnimator;
        private GameObject _classroomYumaStanding;
        private YumaWalkAnimator _classroomYumaAnim;
        private bool _wasNameOnBoard;
        private bool _wasOfficeYumaPresent;
        private bool _wasYumaAtFront;
        private bool _wasYumaWalkingToSeat;
        private bool _wasYumaWalkingOut;
        private GameObject _officeRoot;
        private GameObject _officeYuma;
        private YumaWalkAnimator _officeYumaAnim;
        private GameObject _officeTeacherSitting;
        private TeacherController _teacher;
        private Rigidbody2D _teacherRb;
        private SpriteRenderer[] _teacherRenderers;

        private string _currentRoom = ClassroomId;
        private Vector3 _classroomTeacherPos = new Vector3(0.39f, -0.56f, 0f);
        private Vector3 _officeTeacherPos = new Vector3(2.34f, -1.80f, 0f);
        private bool _bound;

        public string CurrentRoom => _currentRoom;
        public bool IsOfficeActive => _officeRoot != null && _officeRoot.activeSelf;

        public static RoomManager EnsureInstance()
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<RoomManager>();
            if (_instance != null) return _instance;

            var go = new GameObject("[RoomManager]");
            if (Application.isPlaying) DontDestroyOnLoad(go);
            _instance = go.AddComponent<RoomManager>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            EnsureBound();
        }

        public void EnsureBound()
        {
            if (_bound && _officeRoot != null) return;
            _bound = true;

            _classroomRoot = FindInActiveScene("Classroom");
            _classroomHotspots = FindInActiveScene("Hotspots");
            _classroomPointLight = FindInActiveScene("point light");
            _windowGodrays = FindInActiveScene("WindowGodrays");
            _classroomDustMotes = FindInActiveScene("DustMotes");
            _officeRoot = FindRootInActiveScene("TeachersOffice");

            if (_classroomRoot != null)
            {
                var boardTr = _classroomRoot.transform.Find("ChalkboardYumaName");
                if (boardTr != null)
                {
                    _chalkboardYumaName = boardTr.gameObject;
                    _chalkboardAnimator = _chalkboardYumaName.GetComponent<ChalkboardWriteAnimator>();
                }
                var yumaFrontTr = _classroomRoot.transform.Find("ClassroomYumaStanding");
                if (yumaFrontTr != null)
                {
                    _classroomYumaStanding = yumaFrontTr.gameObject;
                    _classroomYumaAnim = _classroomYumaStanding.GetComponent<YumaWalkAnimator>();
                }
            }

            if (_officeRoot == null)
            {
                Debug.LogWarning("[RoomManager] Scene-saved 'TeachersOffice' root not found. Run 'office.build_in_scene' in Edit Mode.");
                return;
            }

            var yumaTr = _officeRoot.transform.Find("OfficeHotspots/OfficeYuma");
            if (yumaTr != null)
            {
                _officeYuma = yumaTr.gameObject;
                _officeYumaAnim = _officeYuma.GetComponent<YumaWalkAnimator>();
                var sr = _officeYuma.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite == null)
                {
                    var standing = Resources.Load<Sprite>("Art/People/yuma_standing");
                    if (standing != null)
                    {
                        sr.sprite = standing;
                        sr.color = Color.white;
                    }
                }
            }

            var sittingTr = _officeRoot.transform.Find("OfficeTeacherSitting");
            if (sittingTr != null)
                _officeTeacherSitting = sittingTr.gameObject;

            _teacher = FindAnyObjectByType<TeacherController>();
            if (_teacher != null)
            {
                _teacherRb = _teacher.GetComponent<Rigidbody2D>();
                _teacherRenderers = _teacher.GetComponentsInChildren<SpriteRenderer>(true);
                _classroomTeacherPos = _teacher.transform.position;
            }

            _officeRoot.SetActive(false);
        }

        public void EnterRoom(string roomId)
        {
            EnsureBound();
            string target = string.Equals(roomId, OfficeId, System.StringComparison.OrdinalIgnoreCase)
                ? OfficeId
                : ClassroomId;

            if (_teacher != null && _currentRoom != target)
            {
                if (_currentRoom == ClassroomId)
                    _classroomTeacherPos = _teacher.transform.position;
                else
                    _officeTeacherPos = _teacher.transform.position;
            }

            bool toOffice = target == OfficeId;
            if (_classroomRoot != null) _classroomRoot.SetActive(!toOffice);
            if (_classroomHotspots != null) _classroomHotspots.SetActive(!toOffice);
            if (_classroomPointLight != null) _classroomPointLight.SetActive(!toOffice);
            if (_windowGodrays != null) _windowGodrays.SetActive(!toOffice);
            if (_classroomDustMotes != null) _classroomDustMotes.SetActive(!toOffice);
            if (_officeRoot != null) _officeRoot.SetActive(toOffice);

            if (_teacher != null)
            {
                _teacher.transform.position = toOffice ? _officeTeacherPos : _classroomTeacherPos;
                if (_teacherRb != null)
                    _teacherRb.linearVelocity = Vector2.zero;
            }

            _currentRoom = target;
            StoryState.Instance.currentRoom = target;
            if (!toOffice)
                FindAnyObjectByType<ClassroomSeatingManager>()?.ApplySeating();
            SyncRoomProps();
        }

        public void SyncOfficeCharacters() => SyncRoomProps();

        public void ResetForNewGame()
        {
            EnsureBound();
            _wasNameOnBoard = false;
            _wasOfficeYumaPresent = false;
            _wasYumaAtFront = false;
            _wasYumaWalkingToSeat = false;
            _wasYumaWalkingOut = false;
            _classroomTeacherPos = new Vector3(0.39f, -0.56f, 0f);
            _officeTeacherPos = new Vector3(2.34f, -1.80f, 0f);
            _currentRoom = ClassroomId;
            if (_teacher != null)
            {
                _teacher.transform.position = _classroomTeacherPos;
                if (_teacherRb != null)
                    _teacherRb.linearVelocity = Vector2.zero;
            }
            EnterRoom(ClassroomId);
        }

        public void SyncRoomProps()
        {
            EnsureBound();
            var state = StoryState.Instance;
            bool inOffice = IsOfficeActive;
            bool teacherSitting = inOffice && state.GetFlag("teacherSittingInOffice");

            bool officeYumaFlag = state.GetFlag("officeYumaPresent");
            bool showOfficeYuma = inOffice && officeYumaFlag;
            if (_officeYuma != null)
            {
                if (showOfficeYuma && !_wasOfficeYumaPresent)
                {
                    _officeYuma.SetActive(true);
                    if (state.GetFlag("officeYumaWalkIn") && _officeYumaAnim != null)
                    {
                        state.SetFlag("officeYumaWalkIn", false);
                        _officeYumaAnim.WalkPath(
                            new[]
                            {
                                new Vector3(2.69f, -1.75f, 0f),
                                new Vector3(1.44f, -2.55f, 0f),
                                new Vector3(0.16f, -2.28f, 0f)
                            },
                            speed: 2.0f,
                            finalFacingX: 1f);
                    }
                    else if (_officeYumaAnim != null)
                    {
                        _officeYumaAnim.SnapIdleAt(new Vector3(0.16f, -2.28f, 0f), 1f);
                    }
                }
                else if (!showOfficeYuma)
                {
                    _officeYumaAnim?.StopWalk();
                    _officeYuma.SetActive(false);
                }
            }
            _wasOfficeYumaPresent = showOfficeYuma;

            if (_officeTeacherSitting != null)
                _officeTeacherSitting.SetActive(teacherSitting);

            if (_teacherRenderers != null)
            {
                for (int i = 0; i < _teacherRenderers.Length; i++)
                {
                    if (_teacherRenderers[i] != null)
                        _teacherRenderers[i].enabled = !teacherSitting;
                }
            }

            bool nameFlag = state.GetFlag("yumaNameOnBoard");
            bool showName = !inOffice && nameFlag;
            if (_chalkboardYumaName != null)
            {
                if (showName && !_wasNameOnBoard)
                {
                    _chalkboardYumaName.SetActive(true);
                    _chalkboardAnimator?.PlayWriteAnimation();
                }
                else if (!showName)
                {
                    _chalkboardYumaName.SetActive(false);
                }
            }
            _wasNameOnBoard = nameFlag && !inOffice;

            bool atFrontFlag = state.GetFlag("yumaStandingAtFront");
            bool walkSeatFlag = state.GetFlag("yumaWalkingToSeat");
            bool walkOutFlag = state.GetFlag("yumaWalkingOut");
            bool showAtFront = !inOffice && atFrontFlag;
            bool showWalkSeat = !inOffice && !atFrontFlag && walkSeatFlag;
            bool showWalkOut = !inOffice && !atFrontFlag && !walkSeatFlag && walkOutFlag;
            if (_classroomYumaStanding != null)
            {
                if (showAtFront && !_wasYumaAtFront)
                {
                    _classroomYumaStanding.SetActive(true);
                    _classroomYumaAnim?.WalkPath(
                        new[]
                        {
                            new Vector3(2.45f, -0.92f, 0f),
                            new Vector3(1.32f, -0.46f, 0f)
                        },
                        speed: 1.9f,
                        finalFacingX: 1f);
                }
                else if (showWalkSeat && !_wasYumaWalkingToSeat)
                {
                    _classroomYumaStanding.SetActive(true);
                    Vector3 startPos = _wasYumaAtFront
                        ? _classroomYumaStanding.transform.position
                        : new Vector3(1.32f, -0.46f, 0f);
                    _classroomYumaAnim?.WalkPath(
                        new[]
                        {
                            startPos,
                            new Vector3(0.35f, -0.45f, 0f),
                            new Vector3(-0.45f, -1.02f, 0f),
                            new Vector3(-1.20f, -1.10f, 0f)
                        },
                        speed: 2.1f,
                        finalFacingX: 1f,
                        onArrived: () =>
                        {
                            state.SetFlag("yumaWalkingToSeat", false);
                            state.SetFlag("yumaAbsent", false);
                            _wasYumaWalkingToSeat = false;
                            if (_classroomYumaStanding != null)
                                _classroomYumaStanding.SetActive(false);
                            FindAnyObjectByType<ClassroomSeatingManager>()?.ApplySeating();
                        });
                }
                else if (showWalkOut && !_wasYumaWalkingOut)
                {
                    FindAnyObjectByType<ClassroomSeatingManager>()?.ApplySeating();
                    _classroomYumaStanding.SetActive(true);
                    _classroomYumaAnim?.WalkPath(
                        new[]
                        {
                            new Vector3(-1.20f, -1.10f, 0f),
                            new Vector3(1.45f, -2.86f, 0f),
                            new Vector3(2.80f, -1.75f, 0f)
                        },
                        speed: 2.1f,
                        finalFacingX: 1f,
                        onArrived: () =>
                        {
                            state.SetFlag("yumaWalkingOut", false);
                            _wasYumaWalkingOut = false;
                            if (_classroomYumaStanding != null)
                                _classroomYumaStanding.SetActive(false);
                        });
                }
                else if (!showAtFront && !showWalkSeat && !showWalkOut)
                {
                    _classroomYumaAnim?.StopWalk();
                    _classroomYumaStanding.SetActive(false);
                    if (_wasYumaWalkingToSeat)
                        FindAnyObjectByType<ClassroomSeatingManager>()?.ApplySeating();
                }
            }
            _wasYumaAtFront = showAtFront;
            _wasYumaWalkingToSeat = showWalkSeat;
            _wasYumaWalkingOut = showWalkOut;
        }

        private static GameObject FindRootInActiveScene(string name)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name) return root;
            }
            return null;
        }

        private static GameObject FindInActiveScene(string name)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid()) return null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var found = FindRecursive(root.transform, name);
                if (found != null) return found.gameObject;
            }
            return null;
        }

        private static Transform FindRecursive(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var found = FindRecursive(t.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
