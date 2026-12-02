using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// A self-contained keyboard race mode for the athletics track.  It is added at
/// runtime so existing scene layouts do not need to be manually rewired.
/// </summary>
public sealed class TrackRaceManager : MonoBehaviour
{
    [Header("Race setup")]
    private static readonly float RaceDistance = 200f + 2f * Mathf.PI * PlayerRadius;
    [Min(0.1f)] public float strideDistance = 1.55f;
    [Min(0.1f)] public float opponentSpeed = 9f;
    [Min(0.1f)] public float fallSeconds = 1.35f;
    [Range(0f, 1f)] public float backgroundVolume = 0.7f;
    [Range(0f, 1f)] public float backgroundVolumeDuringFall = 0.05f;
    private const float PlayerRadius = 34f;
    private const float OpponentRadius = 36.67f;

    private PlayerController player;
    private Transform opponent;
    private CharacterController playerController;
    private Animator playerAnimator;
    private Animator opponentAnimator;
    private Camera raceCamera;
    private SoccerMatchManager football;
    private PlaygroundHUD practiceHud;
    private ThirdPersonCamera freeCamera;
    private AudioSource backgroundAudio;
    private AudioSource fallAudio;
    private SoccerOpponentAI opponentAI;
    private bool opponentAIWasEnabled;
    private bool inRace;
    private bool raceRunning;
    private bool raceFinished;
    private bool waitingForStart = true;
    private bool playerFallen;
    private bool nextMustBeA = true;
    private bool hasFirstStride;
    private float playerProgress;
    private float opponentProgress;
    private float fallUntil;
    private string message = "按 P 開始跑步比賽";
    private GUIStyle titleStyle;
    private GUIStyle infoStyle;
    private Texture2D panelTexture;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AddRaceMode()
    {
        if (GameObject.Find("SoccerPitch") != null && FindFirstObjectByType<TrackRaceManager>() == null)
            new GameObject("Track Race Manager").AddComponent<TrackRaceManager>();
    }

    private void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
        foreach (Transform candidate in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.name == "Opponent_FreeRun") { opponent = candidate; break; }
        playerController = player != null ? player.GetComponent<CharacterController>() : null;
        playerAnimator = player != null ? player.GetComponentInChildren<Animator>() : null;
        opponentAnimator = opponent != null ? opponent.GetComponentInChildren<Animator>(true) : null;

        football = FindFirstObjectByType<SoccerMatchManager>();
        practiceHud = FindFirstObjectByType<PlaygroundHUD>();
        raceCamera = Camera.main;
        freeCamera = raceCamera != null ? raceCamera.GetComponent<ThirdPersonCamera>() : null;
        backgroundAudio = gameObject.AddComponent<AudioSource>();
        backgroundAudio.playOnAwake = false;
        backgroundAudio.loop = true;
        backgroundAudio.volume = backgroundVolume;
        fallAudio = gameObject.AddComponent<AudioSource>();
        fallAudio.playOnAwake = false;
    }

    private void DisableFootballMode()
    {
        if (football != null) football.enabled = false;
        opponentAI = opponent != null ? opponent.GetComponent<SoccerOpponentAI>() : null;
        if (opponentAI != null)
        {
            opponentAIWasEnabled = opponentAI.enabled;
            opponentAI.enabled = false;
        }
        foreach (OpponentFreeRunner runner in FindObjectsByType<OpponentFreeRunner>(FindObjectsSortMode.None)) runner.enabled = false;
        if (practiceHud != null) practiceHud.enabled = false;
        MatchAudioDirector.StopAll();
    }

    private void ConfigureCamera()
    {
        if (freeCamera != null) freeCamera.enabled = false;
        UpdateCamera();
    }

    private void Update()
    {
        if (inRace && WasExitPressed())
        {
            ExitRace();
            return;
        }
        if (WasStartPressed())
        {
            if (!inRace && football != null && !football.IsPracticeMode) return;
            if (!inRace || raceFinished) StartCoroutine(StartRace());
            return;
        }

        if (!raceRunning) return;
        UpdateCamera();
        opponentProgress = Mathf.Min(RaceDistance, opponentProgress + opponentSpeed * Time.deltaTime);
        PlaceRacers();

        if (playerFallen && Time.time >= fallUntil && (fallAudio == null || !fallAudio.isPlaying))
        {
            playerFallen = false;
            hasFirstStride = false;
            backgroundAudio.volume = backgroundVolume;
            message = "站起來了！第一步按 A 或 D 都可以";
            SetRunningAnimation(playerAnimator, false);
        }

        if (!playerFallen)
        {
            if (WasAPressed()) HandleStride(true);
            else if (WasDPressed()) HandleStride(false);
        }

        if (playerProgress >= RaceDistance) FinishRace(true);
        else if (opponentProgress >= RaceDistance) FinishRace(false);
    }

    private IEnumerator StartRace()
    {
        bool enteringRace = !inRace;
        inRace = true;
        if (enteringRace) DisableFootballMode();
        if (opponent != null) opponent.gameObject.SetActive(true);
        ResetRace();
        if (backgroundAudio.clip == null || fallAudio.clip == null)
        {
            message = "載入賽跑音樂中…";
            ResourceRequest music = Resources.LoadAsync<AudioClip>("race_background");
            ResourceRequest fall = Resources.LoadAsync<AudioClip>("race_fall");
            yield return music;
            yield return fall;
            backgroundAudio.clip = music.asset as AudioClip;
            fallAudio.clip = fall.asset as AudioClip;
        }
        if (backgroundAudio.clip != null) backgroundAudio.Play();
        waitingForStart = false;
        message = "預備！";
        yield return new WaitForSeconds(0.8f);
        message = "3";
        yield return new WaitForSeconds(0.7f);
        message = "2";
        yield return new WaitForSeconds(0.7f);
        message = "1";
        yield return new WaitForSeconds(0.7f);
        raceRunning = true;
        message = "開始！第一步按 A 或 D，之後交替按";
        SetRunningAnimation(opponentAnimator, true);
    }

    private void HandleStride(bool pressedA)
    {
        if (hasFirstStride && pressedA != nextMustBeA)
        {
            StartFall();
            return;
        }

        hasFirstStride = true;
        nextMustBeA = !pressedA;
        playerProgress = Mathf.Min(RaceDistance, playerProgress + strideDistance);
        message = nextMustBeA ? "很好！下一步按 A" : "很好！下一步按 D";
        SetRunningAnimation(playerAnimator, true);
        PlaceRacers();
    }

    private void StartFall()
    {
        playerFallen = true;
        backgroundAudio.volume = backgroundVolumeDuringFall;
        if (fallAudio.clip != null) fallAudio.Play();
        fallUntil = Time.time + (fallAudio.clip != null ? fallAudio.clip.length : fallSeconds);
        playerProgress = Mathf.Max(0f, playerProgress - 1.2f);
        message = "跌倒了！要 A、D 交替按才會前進";
        if (player != null)
            player.transform.rotation = player.transform.rotation * Quaternion.Euler(0f, 0f, 82f);
        SetRunningAnimation(playerAnimator, false);
    }

    private void ResetRace()
    {
        raceRunning = false;
        raceFinished = false;
        waitingForStart = true;
        playerFallen = false;
        if (fallAudio != null) fallAudio.Stop();
        if (backgroundAudio != null)
        {
            backgroundAudio.Stop();
            backgroundAudio.volume = backgroundVolume;
        }
        nextMustBeA = true;
        hasFirstStride = false;
        playerProgress = 0f;
        opponentProgress = 0f;
        message = "按 P 開始比賽";
        if (player != null && playerController != null)
        {
            player.enabled = false;
            playerController.enabled = false;
            player.transform.SetPositionAndRotation(TrackPosition(0f, PlayerRadius), TrackRotation(0f, PlayerRadius));
            playerController.enabled = true;
        }
        if (opponent != null) opponent.SetPositionAndRotation(TrackPosition(0f, OpponentRadius), TrackRotation(0f, OpponentRadius));
        SetRunningAnimation(playerAnimator, false);
        SetRunningAnimation(opponentAnimator, false);
        ConfigureCamera();
    }

    private void PlaceRacers()
    {
        if (player != null && !playerFallen)
            player.transform.SetPositionAndRotation(TrackPosition(playerProgress, PlayerRadius), TrackRotation(playerProgress, PlayerRadius));
        if (opponent != null)
        {
            float distance = opponentProgress / RaceDistance * (200f + 2f * Mathf.PI * OpponentRadius);
            opponent.SetPositionAndRotation(TrackPosition(distance, OpponentRadius), TrackRotation(distance, OpponentRadius));
        }
    }

    private void UpdateCamera()
    {
        if (raceCamera == null) return;
        Vector3 focus = TrackPosition(playerProgress, PlayerRadius);
        Vector3 forward = TrackRotation(playerProgress, PlayerRadius) * Vector3.forward;
        Vector3 position = focus - forward * 9f + Vector3.up * 5f;
        // Keep the camera inside the stadium-shaped panorama, including its curved ends.
        Vector3 center = new Vector3(0f, position.y, Mathf.Clamp(position.z, -50f, 50f));
        Vector3 radial = position - center;
        if (radial.magnitude > 39f) position = center + radial.normalized * 39f;
        raceCamera.transform.position = position;
        raceCamera.transform.LookAt(focus + forward * 4f + Vector3.up);
    }

    // Start on the west straight and follow both curves back to the start.
    private static Vector3 TrackPosition(float distance, float radius)
    {
        if (distance <= 30f) return new Vector3(-radius, 0.03f, 20f + distance);
        distance -= 30f;
        float curve = Mathf.PI * radius;
        if (distance <= curve)
        {
            float angle = distance / radius;
            return new Vector3(-radius * Mathf.Cos(angle), 0.03f, 50f + radius * Mathf.Sin(angle));
        }
        distance -= curve;
        if (distance <= 100f) return new Vector3(radius, 0.03f, 50f - distance);
        distance -= 100f;
        if (distance <= curve)
        {
            float angle = distance / radius;
            return new Vector3(radius * Mathf.Cos(angle), 0.03f, -50f - radius * Mathf.Sin(angle));
        }
        return new Vector3(-radius, 0.03f, -50f + Mathf.Min(distance - curve, 70f));
    }

    private static Quaternion TrackRotation(float distance, float radius)
    {
        Vector3 direction = TrackPosition(distance + 0.05f, radius) - TrackPosition(distance - 0.05f, radius);
        return Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    private void ExitRace()
    {
        StopAllCoroutines();
        inRace = false;
        raceRunning = false;
        if (backgroundAudio != null) backgroundAudio.Stop();
        if (fallAudio != null) fallAudio.Stop();
        if (opponent != null) opponent.gameObject.SetActive(false);
        if (opponentAI != null) opponentAI.enabled = opponentAIWasEnabled;
        if (player != null)
        {
            player.SetMatchSpawn(new Vector3(0f, 0.02f, -2.1f), Vector3.forward);
            player.enabled = true;
        }
        if (football != null) football.enabled = true;
        if (practiceHud != null) practiceHud.enabled = true;
        if (freeCamera != null) freeCamera.enabled = true;
    }

    private void FinishRace(bool playerWon)
    {
        raceRunning = false;
        raceFinished = true;
        if (backgroundAudio != null) backgroundAudio.Stop();
        SetRunningAnimation(playerAnimator, false);
        SetRunningAnimation(opponentAnimator, false);
        message = playerWon ? "你贏了劉銘傳！按 P 再跑一次" : "劉銘傳先到終點！按 P 再挑戰";
    }

    private static void SetRunningAnimation(Animator animator, bool running)
    {
        if (animator == null) return;
        animator.applyRootMotion = false;
        animator.SetFloat("Speed", running ? 9f : 0f);
        animator.SetFloat("MotionSpeed", running ? 1.2f : 1f);
    }

    private void OnGUI()
    {
        if (!inRace) return;
        if (titleStyle == null)
        {
            panelTexture = new Texture2D(1, 1);
            panelTexture.SetPixel(0, 0, new Color(0.015f, 0.04f, 0.10f, 0.88f));
            panelTexture.Apply();
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            infoStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(0.88f, 0.95f, 1f) } };
        }

        Rect panel = new Rect(Screen.width * 0.5f - 250f, 16f, 500f, 132f);
        GUI.DrawTexture(panel, panelTexture);
        GUI.Label(new Rect(panel.x, panel.y + 8f, panel.width, 38f), "操場賽跑｜挑戰劉銘傳", titleStyle);
        GUI.Label(new Rect(panel.x, panel.y + 43f, panel.width, 26f), "P：重賽　Esc：返回　A、D 交替按：跑步", infoStyle);
        GUI.Label(new Rect(panel.x, panel.y + 68f, panel.width, 26f), message, infoStyle);
        string progress = $"你 {Mathf.RoundToInt(playerProgress)}/{Mathf.RoundToInt(RaceDistance)} m     劉銘傳 {Mathf.RoundToInt(opponentProgress)}/{Mathf.RoundToInt(RaceDistance)} m";
        GUI.Label(new Rect(panel.x, panel.y + 101f, panel.width, 23f), progress, infoStyle);
    }

    private static bool WasAPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.aKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.A);
#endif
    }
    private static bool WasDPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.dKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.D);
#endif
    }
    private static bool WasStartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.P);
#endif
    }
    private static bool WasExitPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }
}
