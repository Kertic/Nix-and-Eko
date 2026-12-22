using NixAndEko.Art;
using NixAndEko.Combat;
using NixAndEko.Environment;
using NixAndEko.Player;
using UnityEngine;

namespace NixAndEko.Util
{
    /// <summary>
    /// Always-on top-left HUD: Nix's health as a row of embers, and a socket that Eko glows in while
    /// they are riding with her. Small lit shapes rather than bars, drawn at the game's own pixel
    /// size. Kept as IMGUI to match the pause menu / debug HUD stack — no Canvas to wire up.
    /// </summary>
    public class PlayerHud : MonoBehaviour
    {
        public PlayerController player;
        public Health health;
        public EkoSummoner summoner;
        public Eko eko;

        [Header("Layout (native pixels)")]
        public Vector2 origin = new Vector2(12f, 10f);
        public int emberSpacing = 12;

        const int Cell = 11, Socket = 21;

        Sprite _lit, _spent, _socket;
        int _curHp, _maxHp;
        float _lostAt = -9f;

        void Awake()
        {
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (health == null && player != null) health = player.GetComponent<Health>();
            if (summoner == null && player != null) summoner = player.GetComponent<EkoSummoner>();
            if (eko == null && summoner != null) eko = summoner.eko;
        }

        void Update()
        {
            // Poll rather than subscribe — matches DebugHud and side-steps the AddComponent
            // ordering where OnEnable runs before the loader assigns `health`.
            if (health == null) return;
            if (health.Current < _curHp) _lostAt = Time.unscaledTime;
            _curHp = health.Current;
            _maxHp = health.config != null ? health.config.maxHealth : Mathf.Max(_maxHp, 1);
        }

        void OnGUI()
        {
            if (PauseMenu.IsGameplayPaused) return;   // hide while the pause menu is up
            if (health == null || Event.current.type != EventType.Repaint) return;
            if (_lit == null) Paint();

            int px = Mathf.Max(1, Mathf.RoundToInt(Screen.height / (float)Glowroot.ScreenH));
            bool ekoHome = eko == null || !eko.Active;

            Draw(_socket, origin.x, origin.y, px);
            if (ekoHome)
            {
                // Eko's cell is larger than the socket: centre one on the other.
                Sprite s = EkoArt.At(Time.unscaledTime);
                Draw(s, origin.x + (Socket - s.rect.width) / 2, origin.y + (Socket - s.rect.height) / 2, px);
            }

            for (int i = 0; i < _maxHp; i++)
            {
                bool lit = i < _curHp;
                // The one just lost blinks out instead of simply vanishing.
                if (i == _curHp && Time.unscaledTime - _lostAt < .5f) lit = (int)((Time.unscaledTime - _lostAt) * 16f) % 2 == 0;
                Draw(lit ? _lit : _spent, origin.x + Socket + 5 + i * emberSpacing, origin.y + (Socket - Cell) / 2, px);
            }
        }

        static void Draw(Sprite s, float x, float y, int px) =>
            GUI.DrawTexture(new Rect(Mathf.Round(x) * px, Mathf.Round(y) * px, s.rect.width * px, s.rect.height * px), s.texture);

        void Paint()
        {
            _lit = Ember(Glowroot.Void[1], Glowroot.Ember[0], Glowroot.Ember[1], Glowroot.Ember[2]);
            _spent = Ember(Glowroot.Void[1], Glowroot.Stone[0], Glowroot.Stone[0], Glowroot.Stone[1]);
            var c = new PixelCanvas(Socket, Socket);
            c.Disc(10, 10, 10.3f, Glowroot.Void[3]);
            c.Disc(10, 10, 9.2f, Glowroot.Void[1]);
            _socket = c.ToSprite();
        }

        /// <summary>A small flame-cut diamond with a dark edge, so it holds up over any backdrop.</summary>
        static Sprite Ember(Color32 edge, Color32 rim, Color32 body, Color32 core)
        {
            var c = new PixelCanvas(Cell, Cell);
            for (int y = 0; y < Cell; y++)
            for (int x = 0; x < Cell; x++)
            {
                float d = Mathf.Abs(x - 5) * 1.35f + Mathf.Abs(y - 5);
                if (d <= 5.4f) c.Set(x, y, d > 4.1f ? edge : d > 2.8f ? rim : d > 1.2f ? body : core);
            }
            return c.ToSprite();
        }

        void OnDestroy()
        {
            foreach (var s in new[] { _lit, _spent, _socket })
                if (s != null) { Destroy(s.texture); Destroy(s); }
        }
    }
}
