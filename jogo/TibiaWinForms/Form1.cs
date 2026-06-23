using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TibiaWinForms
{
    public class Form1 : Form
    {
        // ═══ MAPA ════════════════════════════════════════════════════
        private const int NUM_ZONES = 7;
        private const int ZONE_H = 40;                 // altura de cada zona
        private const int WORLD_W = 120, WORLD_H = NUM_ZONES * ZONE_H; // 280
        private const int TILE_SZ = 28;
        private const int VIEW_C = 34, VIEW_R = 22;
        private char[,] map = new char[WORLD_H, WORLD_W];
        private int[,] tileVar = new int[WORLD_H, WORLD_W];
        private int camX = 0, camY = 0;

        // zona 0..6 (Floresta, Bosque, Cavernas, Montanha, Covil, Abismo, Geleira)
        private int GetBiome(int y)
        {
            int z = y / ZONE_H;
            if (z < 0) z = 0;
            if (z > NUM_ZONES - 1) z = NUM_ZONES - 1;
            return z;
        }

        // ═══ JOGADOR ══════════════════════════════════════════════════
        private int playerX = 5, playerY = 5;
        private int playerHp = 100, playerMaxHp = 100;
        private int playerMp = 100, playerMaxMp = 100;
        private int playerBaseAtk = 15, playerDef = 5;
        private int playerLvl = 1, playerExp = 0, playerExpNeeded = 100;
        private int playerGold = 0;

        // ═══ ANIMAÇÃO DO JOGADOR ══════════════════════════════════════
        private float playerRenderX = 5, playerRenderY = 5;   // posição interpolada (tiles, float)
        private int playerFacing = 0;        // 0=baixo 1=cima 2=esq 3=dir
        private float playerWalkPhase = 0;   // fase da passada
        private int playerHitFlash = 0;      // frames de flash ao tomar dano
        private float playerLungeX = 0, playerLungeY = 0; // avanço de ataque
        private float shakeX = 0, shakeY = 0; // screen shake

        private DateTime lastMoveTime = DateTime.MinValue;
        private const int MOVE_MS = 150;
        private Queue<Point> movePath = new Queue<Point>();

        // ═══ COMBATE ══════════════════════════════════════════════════
        private Monster targetMonster = null;
        private bool attacking = false;
        private DateTime lastCombatTime = DateTime.MinValue;
        private const int COMBAT_MS = 1500;

        // ═══ MAGIA ════════════════════════════════════════════════════
        private string animType = "";
        private int animMX = -1, animMY = -1;
        private Timer spellTimer;

        private class PoisonEffect
        {
            public Monster Target;
            public int TicksLeft;
            public int DmgPerTick;
        }
        private List<PoisonEffect> poisonEffects = new List<PoisonEffect>();

        // ═══ PET ══════════════════════════════════════════════════════
        private class Pet
        {
            public string Type;
            public int Atk;
            public float PX, PY;
        }
        private Pet activePet = null;
        private bool hasLobo = false;
        private bool hasDragao = false;

        // ═══ MONSTROS ═════════════════════════════════════════════════
        private class Monster
        {
            public int X, Y;
            public string Type;
            public int Hp, MaxHp, Atk, Def, ExpReward, Gold, MinLevel;
            public bool Aggressive;
            public float OffY2;
            public int MoveTimer;
            public bool Poisoned;
            // animação
            public float RenderX, RenderY;   // posição interpolada (tiles, float)
            public int Facing;               // 0=baixo 1=cima 2=esq 3=dir
            public int HitFlash;             // frames de flash ao ser atingido
            public float WalkPhase;          // fase da passada
            public float LungeX, LungeY;     // avanço de ataque
            public bool Spawned;             // já inicializou RenderX/Y?
            public bool Provoked;            // foi atingido → persegue mesmo sendo passivo
        }
        private List<Monster> monsters = new List<Monster>();

        private struct MDef
        {
            public string Type;
            public int MinLvl, MaxHp, Atk, Def, Exp, Gold;
            public bool Agg;
            public int Zone;     // 0..6
            public int DropTier; // 0..5 (raridade base do drop; 5 = vermelho)
        }
        // Atributos rebalanceados: cada zona é uma parede de dificuldade.
        private MDef[] mdefs = new MDef[]
        {
            // Zona 0 — Floresta
            new MDef{Type="Rato",       Zone=0, MinLvl=1,  MaxHp=35,    Atk=7,   Def=0,   Exp=35,    Gold=2,    Agg=false, DropTier=0},
            new MDef{Type="Morcego",    Zone=0, MinLvl=1,  MaxHp=30,    Atk=9,   Def=0,   Exp=40,    Gold=2,    Agg=false, DropTier=0},
            // Zona 1 — Bosque
            new MDef{Type="Cobra",      Zone=1, MinLvl=6,  MaxHp=90,    Atk=18,  Def=3,   Exp=90,    Gold=8,    Agg=true,  DropTier=0},
            new MDef{Type="Lobo",       Zone=1, MinLvl=7,  MaxHp=120,   Atk=24,  Def=4,   Exp=120,   Gold=12,   Agg=true,  DropTier=1},
            new MDef{Type="Urso",       Zone=1, MinLvl=9,  MaxHp=180,   Atk=30,  Def=6,   Exp=170,   Gold=20,   Agg=true,  DropTier=1},
            // Zona 2 — Cavernas
            new MDef{Type="Orc",        Zone=2, MinLvl=13, MaxHp=260,   Atk=40,  Def=8,   Exp=280,   Gold=30,   Agg=true,  DropTier=1},
            new MDef{Type="Minotauro",  Zone=2, MinLvl=15, MaxHp=340,   Atk=48,  Def=11,  Exp=360,   Gold=45,   Agg=true,  DropTier=2},
            // Zona 3 — Montanha de Pedra
            new MDef{Type="Cyclops",    Zone=3, MinLvl=20, MaxHp=520,   Atk=62,  Def=16,  Exp=600,   Gold=80,   Agg=true,  DropTier=2},
            new MDef{Type="Golem",      Zone=3, MinLvl=22, MaxHp=680,   Atk=55,  Def=28,  Exp=720,   Gold=100,  Agg=true,  DropTier=2},
            // Zona 4 — Covil dos Dragões
            new MDef{Type="Dragao",     Zone=4, MinLvl=30, MaxHp=1200,  Atk=95,  Def=32,  Exp=1600,  Gold=300,  Agg=true,  DropTier=3},
            new MDef{Type="DarkDragao", Zone=4, MinLvl=40, MaxHp=2600,  Atk=140, Def=48,  Exp=4000,  Gold=800,  Agg=true,  DropTier=4},
            // Zona 5 — Abismo Infernal (itens vermelhos)
            new MDef{Type="Esqueleto",  Zone=5, MinLvl=55, MaxHp=4500,  Atk=200, Def=65,  Exp=9000,  Gold=2000, Agg=true,  DropTier=5},
            new MDef{Type="Demonio",    Zone=5, MinLvl=65, MaxHp=7000,  Atk=260, Def=80,  Exp=16000, Gold=4000, Agg=true,  DropTier=5},
            // Zona 6 — Geleira Eterna (mais forte do jogo)
            new MDef{Type="GiganteGelo",Zone=6, MinLvl=80, MaxHp=12000, Atk=340, Def=100, Exp=40000, Gold=8000, Agg=true,  DropTier=5},
        };

        // ═══ ITENS ════════════════════════════════════════════════════
        private class GroundItem
        {
            public int X = 0, Y = 0;
            public int BonusAtk = 0, BonusDef = 0, BonusMAtk = 0, BonusMp = 0;
            public int Rarity = 0, GoldAmt = 0;
            public string ItemName = null, Slot = null, PetType = null;
        }
        private List<GroundItem> ground = new List<GroundItem>();

        private class GameItem
        {
            public string Name = null, Slot = null, PetType = null;
            public int BonusAtk = 0, BonusDef = 0, BonusMAtk = 0, BonusMp = 0, Rarity = 0;
            public int Bonus
            {
                get { return BonusAtk > 0 ? BonusAtk : BonusDef; }
                set { BonusAtk = value; BonusDef = value; }
            }
            public override string ToString()
            {
                if (PetType != null) return "[PET] " + Name;
                string d = "";
                if (BonusAtk > 0) d += "+" + BonusAtk + "Atk ";
                if (BonusDef > 0) d += "+" + BonusDef + "Def ";
                if (BonusMAtk > 0) d += "+" + BonusMAtk + "MAtk ";
                if (BonusMp > 0) d += "+" + BonusMp + "MP ";
                return Name + " (" + d.Trim() + ")";
            }
        }
        private Dictionary<string, GameItem> equipped = new Dictionary<string, GameItem>();

        // ═══ NEARBY ══════════════════════════════════════════════════
        private List<Monster> nearbyList = new List<Monster>();

        // ═══ FLOATING TEXT ════════════════════════════════════════════
        private class FT
        {
            public float X, Y, Alpha = 1f, VY = 0.8f;
            public string Text;
            public Color Color;
        }
        private List<FT> floats = new List<FT>();

        // ═══ PARTÍCULAS ═══════════════════════════════════════════════
        // Coordenadas em PIXELS DO MUNDO (tile * TILE_SZ). Render = world - cam*TILE_SZ.
        private class Particle
        {
            public float X, Y, VX, VY, Life, MaxLife, Size;
            public Color Color;
            public bool Gravity;
            public int Kind; // 0=círculo 1=faísca/linha 2=estrela
        }
        private List<Particle> particles = new List<Particle>();

        // ═══ PROJÉTEIS (flecha / magia) ═══════════════════════════════
        private class Shot
        {
            public float X, Y, TX, TY, Prog;
            public Color C;
            public int Kind; // 0=flecha 1=bola mágica
        }
        private List<Shot> shots = new List<Shot>();

        private void SpawnShot(float worldX, float worldY, float tWorldX, float tWorldY, Color c, int kind)
        {
            shots.Add(new Shot { X = worldX, Y = worldY, TX = tWorldX, TY = tWorldY, Prog = 0f, C = c, Kind = kind });
        }

        private void SpawnParticles(float worldPxX, float worldPxY, Color c,
            int count, float speed, float size, bool gravity, int kind = 0)
        {
            for (int i = 0; i < count; i++)
            {
                double ang = rnd.NextDouble() * Math.PI * 2;
                float sp = (float)(speed * (0.4 + rnd.NextDouble()));
                particles.Add(new Particle
                {
                    X = worldPxX,
                    Y = worldPxY,
                    VX = (float)Math.Cos(ang) * sp,
                    VY = (float)Math.Sin(ang) * sp,
                    Life = 1f,
                    MaxLife = 1f,
                    Size = (float)(size * (0.6 + rnd.NextDouble() * 0.8)),
                    Color = c,
                    Gravity = gravity,
                    Kind = kind
                });
            }
        }

        // jato direcional (ex.: sangue na direção do golpe)
        private void SpawnSpray(float worldPxX, float worldPxY, Color c,
            int count, float dirX, float dirY, float speed, float size)
        {
            for (int i = 0; i < count; i++)
            {
                float spread = (float)((rnd.NextDouble() - 0.5) * 1.4);
                float bx = dirX + spread, by = dirY + (float)((rnd.NextDouble() - 0.5) * 1.4);
                float len = (float)Math.Sqrt(bx * bx + by * by); if (len < 0.01f) len = 1;
                float sp = (float)(speed * (0.5 + rnd.NextDouble()));
                particles.Add(new Particle
                {
                    X = worldPxX,
                    Y = worldPxY,
                    VX = bx / len * sp,
                    VY = by / len * sp,
                    Life = 1f,
                    MaxLife = 1f,
                    Size = (float)(size * (0.6 + rnd.NextDouble() * 0.8)),
                    Color = c,
                    Gravity = true,
                    Kind = 1
                });
            }
        }

        private void Shake(float amount)
        {
            shakeX = (float)((rnd.NextDouble() - 0.5) * 2 * amount);
            shakeY = (float)((rnd.NextDouble() - 0.5) * 2 * amount);
        }

        // ═══ SONS ════════════════════════════════════════════════════
        private void Beep(int f, int d)
        {
            try { System.Threading.Tasks.Task.Run(() => Console.Beep(f, d)); } catch { }
        }

        // ═══ UI ═══════════════════════════════════════════════════════
        private Panel canvas, sidebar, spellBar;
        private Panel hpFill, hpBar, mpFill, mpBar, expFill, expBar;
        private Panel mobHpFill, mobHpBar;
        private Panel equipGrid;
        private Label lblLvl, lblHp, lblMp, lblExp, lblGold;
        private Label lblMobName, lblMobHp, lblPet;
        private ListBox lstNearby, lstInv, lstLog;
        private ContextMenuStrip ctxInv, ctxEquip;
        private Button btnFire, btnIce, btnPoison;
        private Button btnPetLobo, btnPetDragao;
        private Timer gameTick, animTick, poisonTick;
        private Random rnd = new Random();
        private int tick = 0;
        private string clickedSlotKey = null;

        // ─────────────────────────────────────────────────────────────
        public Form1()
        {
            BuildUI();
            BuildWorld();

            gameTick = new Timer { Interval = 800 };
            gameTick.Tick += GameTick;
            gameTick.Start();

            animTick = new Timer { Interval = 50 };
            animTick.Tick += AnimTick;
            animTick.Start();

            spellTimer = new Timer { Interval = 300 };
            spellTimer.Tick += (s, e) => { animType = ""; animMX = animMY = -1; spellTimer.Stop(); };

            poisonTick = new Timer { Interval = 1000 };
            poisonTick.Tick += PoisonTick;
            poisonTick.Start();
        }

        // ══════════════════════════════════════════════════════════════
        //  BUILD UI
        // ══════════════════════════════════════════════════════════════
        private void BuildUI()
        {
            Text = "⚔ Tibia Form — Tale of a Knight";
            Size = new Size(1700, 980);
            WindowState = FormWindowState.Maximized;
            BackColor = Color.FromArgb(10, 8, 6);

            // CRITICAL: KeyPreview true para capturar teclas antes dos botões
            KeyPreview = true;
            KeyDown += OnKey;

            int canvasW = VIEW_C * TILE_SZ;
            int canvasH = VIEW_R * TILE_SZ;

            canvas = new Panel
            {
                Location = new Point(8, 8),
                Size = new Size(canvasW, canvasH),
                BackColor = Color.Black,
                // CRITICAL: TabStop false para que o canvas não capture o foco do teclado
                TabStop = false
            };
            canvas.Paint += DrawCanvas;
            canvas.MouseClick += CanvasClick;
            DB(canvas);
            Controls.Add(canvas);

            // Spell bar abaixo do canvas
            spellBar = new Panel
            {
                Location = new Point(8, canvasH + 12),
                Size = new Size(canvasW, 52),
                BackColor = Color.FromArgb(18, 14, 10),
                TabStop = false
            };
            Controls.Add(spellBar);

            int spW = canvasW / 3 - 6;
            btnFire = SpBtn("🔥 FOGO  (10MP/20dmg)", Color.FromArgb(150, 30, 8), 0, spW);
            btnFire.Click += (s, e) => { CastSpell("FOGO"); ReturnFocusToForm(); };
            btnFire.TabStop = false;
            spellBar.Controls.Add(btnFire);

            btnIce = SpBtn("❄ GELO  (10MP/20dmg)", Color.FromArgb(10, 40, 140), 1, spW);
            btnIce.Click += (s, e) => { CastSpell("GELO"); ReturnFocusToForm(); };
            btnIce.TabStop = false;
            spellBar.Controls.Add(btnIce);

            btnPoison = SpBtn("☠ VENENO (10MP/30+25dmg)", Color.FromArgb(40, 100, 20), 2, spW);
            btnPoison.Click += (s, e) => { CastSpell("VENENO"); ReturnFocusToForm(); };
            btnPoison.TabStop = false;
            spellBar.Controls.Add(btnPoison);

            // Sidebar direita
            int sx = canvasW + 18;
            sidebar = new Panel
            {
                Location = new Point(sx, 8),
                Size = new Size(610, canvasH + 56),
                BackColor = Color.FromArgb(18, 14, 10),
                TabStop = false
            };
            DB(sidebar);
            Controls.Add(sidebar);

            int c1 = 8, c2 = 315;

            // ── COLUNA ESQUERDA ──────────────────────────────────────
            L(sidebar, "⚔  CAVALEIRO", c1, 6, 13, Color.FromArgb(255, 200, 60), true, 295);
            lblLvl = L(sidebar, "", c1, 30, 9, Color.FromArgb(200, 185, 150), false, 295);
            Bar(sidebar, c1, 52, "HP", Color.FromArgb(205, 50, 50), out hpBar, out hpFill, out lblHp);
            Bar(sidebar, c1, 74, "MP", Color.FromArgb(50, 110, 225), out mpBar, out mpFill, out lblMp);
            Bar(sidebar, c1, 96, "EXP", Color.FromArgb(190, 150, 20), out expBar, out expFill, out lblExp);
            lblGold = L(sidebar, "💰 0 gold", c1, 118, 10, Color.FromArgb(230, 195, 55), false, 170);
            L(sidebar, "EQUIPAMENTOS", c1, 140, 9, Color.FromArgb(140, 130, 100), true, 295);

            equipGrid = new Panel
            {
                Location = new Point(c1, 158),
                Size = new Size(290, 500),
                BackColor = Color.Transparent,
                TabStop = false
            };
            equipGrid.Paint += DrawEquipGrid;
            equipGrid.MouseClick += EquipGridClick;
            sidebar.Controls.Add(equipGrid);

            // ── COLUNA DIREITA ───────────────────────────────────────
            L(sidebar, "ALVOS PRÓXIMOS  (clique → atacar)", c2, 6, 9, Color.FromArgb(140, 130, 100), true, 285);

            lstNearby = new ListBox
            {
                Font = new Font("Segoe UI", 9),
                BackColor = Color.FromArgb(22, 18, 14),
                ForeColor = Color.White,
                Location = new Point(c2, 24),
                Size = new Size(285, 140),
                BorderStyle = BorderStyle.FixedSingle,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 20,
                TabStop = false
            };
            lstNearby.DrawItem += NearbyDraw;
            lstNearby.MouseClick += NearbyClick;
            sidebar.Controls.Add(lstNearby);

            L(sidebar, "ALVO SELECIONADO", c2, 172, 9, Color.FromArgb(140, 130, 100), true, 285);
            lblMobName = L(sidebar, "— nenhum —", c2, 190, 11, Color.FromArgb(230, 120, 60), true, 285);

            mobHpBar = new Panel { Location = new Point(c2, 212), Size = new Size(285, 13), BackColor = Color.FromArgb(50, 18, 18) };
            sidebar.Controls.Add(mobHpBar);
            mobHpFill = new Panel { Location = Point.Empty, Size = new Size(285, 13), BackColor = Color.FromArgb(190, 40, 40) };
            mobHpBar.Controls.Add(mobHpFill);
            lblMobHp = L(sidebar, "", c2, 228, 8, Color.White, false, 285);

            L(sidebar, "PETS", c2, 250, 9, Color.FromArgb(140, 130, 100), true, 285);
            lblPet = L(sidebar, "Nenhum pet.", c2, 268, 9, Color.FromArgb(180, 170, 130), false, 285);
            lblPet.Size = new Size(285, 38);

            btnPetLobo = Btn(sidebar, "🐺 Ativar Lobo", c2, 310, Color.FromArgb(90, 70, 30));
            btnPetLobo.Click += (s, e) => { AtivarPet("LOBO"); ReturnFocusToForm(); };
            btnPetLobo.TabStop = false;
            btnPetLobo.Visible = false;

            btnPetDragao = Btn(sidebar, "🐉 Ativar Dragão", c2, 344, Color.FromArgb(80, 20, 120));
            btnPetDragao.Click += (s, e) => { AtivarPet("DRAGAO"); ReturnFocusToForm(); };
            btnPetDragao.TabStop = false;
            btnPetDragao.Visible = false;

            L(sidebar, "MOCHILA  (clique direito → equipar)", c2, 386, 9, Color.FromArgb(140, 130, 100), true, 285);
            lstInv = new ListBox
            {
                Font = new Font("Segoe UI", 9),
                BackColor = Color.FromArgb(22, 18, 14),
                ForeColor = Color.White,
                Location = new Point(c2, 404),
                Size = new Size(285, 165),
                BorderStyle = BorderStyle.FixedSingle,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 32,
                TabStop = false
            };
            lstInv.MouseDown += InvMouseDown;
            lstInv.DrawItem += InvDrawItem;
            sidebar.Controls.Add(lstInv);

            ctxInv = new ContextMenuStrip { BackColor = Color.FromArgb(28, 22, 16), ForeColor = Color.White };
            ctxInv.Items.Add("Equipar / Usar Pet", null, InvEquip);
            ctxInv.Items.Add("Jogar Fora", null, InvDelete);

            ctxEquip = new ContextMenuStrip { BackColor = Color.FromArgb(28, 22, 16), ForeColor = Color.White };
            ctxEquip.Items.Add("Desequipar", null, EquipRemove);

            L(sidebar, "LOG", c2, 578, 9, Color.FromArgb(140, 130, 100), true, 285);
            lstLog = new ListBox
            {
                Font = new Font("Consolas", 8),
                BackColor = Color.FromArgb(10, 8, 6),
                ForeColor = Color.FromArgb(90, 210, 90),
                Location = new Point(c2, 596),
                Size = new Size(285, 185),
                BorderStyle = BorderStyle.None,
                TabStop = false
            };
            sidebar.Controls.Add(lstLog);

            // Garante que o form recebe o foco ao iniciar
            this.ActiveControl = null;
            RefreshStatus();
        }

        // Retorna foco ao form após clicar em botão
        private void ReturnFocusToForm()
        {
            this.ActiveControl = null;
            this.Focus();
        }

        private Button SpBtn(string t, Color bc, int idx, int w)
        {
            var b = new Button
            {
                Text = t,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = bc,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(idx * (w + 4) + 2, 4),
                Size = new Size(w, 44)
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(
                Math.Min(255, bc.R + 50), Math.Min(255, bc.G + 50), Math.Min(255, bc.B + 50));
            return b;
        }

        private void DB(Control c) =>
            typeof(Panel).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty |
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic, null, c, new object[] { true });

        private Label L(Panel p, string t, int x, int y, int fs, Color fc, bool bold, int w)
        {
            var l = new Label
            {
                Text = t,
                Font = new Font("Segoe UI", fs, bold ? FontStyle.Bold : FontStyle.Regular),
                ForeColor = fc,
                Location = new Point(x, y),
                Size = new Size(w, 22),
                BackColor = Color.Transparent
            };
            p.Controls.Add(l); return l;
        }

        private void Bar(Panel p, int x, int y, string lbl, Color fc,
            out Panel bg, out Panel fill, out Label txt)
        {
            L(p, lbl, x, y, 8, Color.FromArgb(130, 120, 95), true, 32);
            bg = new Panel { Location = new Point(x + 34, y + 2), Size = new Size(204, 12), BackColor = Color.FromArgb(32, 28, 22) };
            p.Controls.Add(bg);
            fill = new Panel { Location = Point.Empty, Size = new Size(204, 12), BackColor = fc };
            bg.Controls.Add(fill);
            txt = L(p, "", x + 242, y, 7, Color.FromArgb(195, 185, 155), false, 32);
        }

        private Button Btn(Panel p, string t, int x, int y, Color bc)
        {
            var b = new Button
            {
                Text = t,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                BackColor = bc,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Location = new Point(x, y),
                Size = new Size(285, 30)
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(
                Math.Min(255, bc.R + 40), Math.Min(255, bc.G + 40), Math.Min(255, bc.B + 40));
            p.Controls.Add(b); return b;
        }

        // ══════════════════════════════════════════════════════════════
        //  MUNDO
        // ══════════════════════════════════════════════════════════════
        private void BuildWorld()
        {
            monsters.Clear(); ground.Clear();
            targetMonster = null; attacking = false;
            poisonEffects.Clear();
            for (int y = 0; y < WORLD_H; y++)
                for (int x = 0; x < WORLD_W; x++)
                {
                    tileVar[y, x] = rnd.Next(8);
                    if (y == 0 || y == WORLD_H - 1 || x == 0 || x == WORLD_W - 1) map[y, x] = '#';
                    else if (rnd.Next(100) < 11 && (x > 6 || y > 6)) map[y, x] = '#';
                    else map[y, x] = '.';
                }
            foreach (var d in mdefs)
            {
                int cnt;
                switch (d.Type)
                {
                    case "GiganteGelo": cnt = 2; break;
                    case "Demonio": cnt = 3; break;
                    case "Esqueleto": cnt = 4; break;
                    case "DarkDragao": cnt = 3; break;
                    case "Dragao": cnt = 5; break;
                    case "Cyclops": case "Golem": cnt = 7; break;
                    case "Orc": case "Minotauro": cnt = 9; break;
                    default: cnt = 11; break;
                }
                for (int i = 0; i < cnt; i++) SpawnMob(d);
            }
            UpdateCam();
        }

        private void SpawnMob(MDef d)
        {
            // dentro da faixa Y da zona do monstro
            int yMin = d.Zone * ZONE_H + 1;
            int yMax = (d.Zone + 1) * ZONE_H - 1;
            if (yMax > WORLD_H - 2) yMax = WORLD_H - 2;
            for (int t2 = 0; t2 < 600; t2++)
            {
                int rx = rnd.Next(2, WORLD_W - 2), ry = rnd.Next(Math.Max(2, yMin), yMax);
                if (map[ry, rx] == '.' && !(playerX == rx && playerY == ry) && GetMob(rx, ry) == null)
                {
                    monsters.Add(new Monster
                    {
                        X = rx,
                        Y = ry,
                        Type = d.Type,
                        Hp = d.MaxHp,
                        MaxHp = d.MaxHp,
                        Atk = d.Atk,
                        Def = d.Def,
                        ExpReward = d.Exp,
                        Gold = d.Gold,
                        MinLevel = d.MinLvl,
                        Aggressive = d.Agg,
                        RenderX = rx,
                        RenderY = ry,
                        Spawned = true
                    });
                    return;
                }
            }
        }

        private Monster GetMob(int x, int y) => monsters.Find(m => m.X == x && m.Y == y);

        private void UpdateCam()
        {
            camX = Math.Max(0, Math.Min(WORLD_W - VIEW_C, playerX - VIEW_C / 2));
            camY = Math.Max(0, Math.Min(WORLD_H - VIEW_R, playerY - VIEW_R / 2));
        }

        private void UpdateNearby()
        {
            nearbyList.Clear();
            foreach (var m in monsters)
            {
                int d = Math.Abs(m.X - playerX) + Math.Abs(m.Y - playerY);
                if (d <= 12) nearbyList.Add(m);
            }
            nearbyList.Sort((a, b) =>
                (Math.Abs(a.X - playerX) + Math.Abs(a.Y - playerY))
               - (Math.Abs(b.X - playerX) + Math.Abs(b.Y - playerY)));
            lstNearby.Items.Clear();
            foreach (var m in nearbyList) lstNearby.Items.Add(m);
        }

        // ══════════════════════════════════════════════════════════════
        //  DRAW CANVAS
        // ══════════════════════════════════════════════════════════════
        private void DrawCanvas(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // screen shake
            var shakeState = g.Save();
            g.TranslateTransform(shakeX, shakeY);

            // ── CAMADA 1: terreno, itens no chão e overlay de magia ──
            for (int row = 0; row < VIEW_R; row++)
                for (int col = 0; col < VIEW_C; col++)
                {
                    int wx = camX + col, wy = camY + row;
                    if (wx < 0 || wx >= WORLD_W || wy < 0 || wy >= WORLD_H) continue;
                    int sx = col * TILE_SZ, sy = row * TILE_SZ;
                    var rect = new Rectangle(sx, sy, TILE_SZ, TILE_SZ);
                    int biome = GetBiome(wy), v = tileVar[wy, wx];

                    if (map[wy, wx] == '#') DrawWall(g, rect, biome, v, wx, wy);
                    else DrawFloor(g, rect, biome, v);

                    var gi = ground.Find(i => i.X == wx && i.Y == wy);
                    if (gi != null) DrawGroundItem(g, gi, sx, sy);

                    if (wx == animMX && wy == animMY && animType != "")
                    {
                        Color ac = animType == "FOGO" ? Color.FromArgb(200, 255, 110, 10) :
                                   animType == "GELO" ? Color.FromArgb(200, 60, 190, 255) :
                                   Color.FromArgb(200, 80, 220, 40);
                        g.FillRectangle(new SolidBrush(ac), rect);
                    }
                }

            // ── CAMADA 2: entidades desenhadas por ordem de Y (sempre por cima do chão) ──
            var draws = new List<KeyValuePair<float, object>>();
            foreach (var m in monsters)
            {
                if (m.X < camX - 1 || m.X > camX + VIEW_C || m.Y < camY - 1 || m.Y > camY + VIEW_R) continue;
                draws.Add(new KeyValuePair<float, object>(m.RenderY, m));
            }
            draws.Add(new KeyValuePair<float, object>(playerRenderY, "PLAYER"));
            if (activePet != null) draws.Add(new KeyValuePair<float, object>(activePet.PY / (float)TILE_SZ, "PET"));
            draws.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (var dz in draws)
            {
                if (dz.Value is Monster mob) DrawMonsterEntity(g, mob);
                else if (dz.Value is string tag && tag == "PLAYER")
                {
                    int psx = (int)Math.Round((playerRenderX - camX) * TILE_SZ + playerLungeX);
                    int psy = (int)Math.Round((playerRenderY - camY) * TILE_SZ + playerLungeY);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(70, 0, 0, 0)), psx + 5, psy + TILE_SZ - 6, TILE_SZ - 10, 5);
                    DrawEliteAura(g, psx, psy);
                    float by2 = (float)(Math.Sin(tick * 0.15) * 1.2);
                    DrawPlayer(g, psx, (int)(psy + by2));
                    if (playerHitFlash > 0)
                    {
                        int fa = Math.Min(160, playerHitFlash * 45);
                        g.FillEllipse(new SolidBrush(Color.FromArgb(fa, 255, 80, 60)), psx + 3, psy + 3, TILE_SZ - 6, TILE_SZ - 6);
                    }
                }
                else if (activePet != null) // PET
                    DrawPet(g, activePet, (int)activePet.PX - camX * TILE_SZ, (int)activePet.PY - camY * TILE_SZ);
            }

            // ── projéteis (flechas e magias voando) ──
            foreach (var sh in shots)
            {
                float fx = sh.X + (sh.TX - sh.X) * sh.Prog, fy = sh.Y + (sh.TY - sh.Y) * sh.Prog;
                float rx = fx - camX * TILE_SZ, ry = fy - camY * TILE_SZ;
                float dx = sh.TX - sh.X, dy = sh.TY - sh.Y;
                float len = (float)Math.Sqrt(dx * dx + dy * dy); if (len < 0.01f) len = 1;
                dx /= len; dy /= len;
                if (sh.Kind == 0) // flecha
                {
                    using (var pen = new Pen(Color.FromArgb(230, 215, 170), 2.5f))
                        g.DrawLine(pen, rx - dx * 8, ry - dy * 8, rx + dx * 6, ry + dy * 6);
                    g.FillPolygon(new SolidBrush(Color.FromArgb(230, 230, 230)), new PointF[] {
                        new PointF(rx + dx * 8, ry + dy * 8),
                        new PointF(rx + dx * 2 - dy * 3, ry + dy * 2 + dx * 3),
                        new PointF(rx + dx * 2 + dy * 3, ry + dy * 2 - dx * 3) });
                }
                else // bola mágica
                {
                    using (var br = new SolidBrush(Color.FromArgb(200, sh.C)))
                        g.FillEllipse(br, rx - 6, ry - 6, 12, 12);
                    using (var br2 = new SolidBrush(Color.FromArgb(120, 255, 255, 255)))
                        g.FillEllipse(br2, rx - 3, ry - 3, 5, 5);
                }
            }

            // ── PARTÍCULAS ──
            foreach (var p in particles)
            {
                float rx = p.X - camX * TILE_SZ, ry = p.Y - camY * TILE_SZ;
                if (rx < -20 || rx > VIEW_C * TILE_SZ + 20 || ry < -20 || ry > VIEW_R * TILE_SZ + 20) continue;
                int a = (int)(Math.Max(0f, p.Life) * 255);
                Color c = Color.FromArgb(a, p.Color);
                if (p.Kind == 1) // faísca/linha
                {
                    using (var pen = new Pen(c, Math.Max(1f, p.Size * 0.5f)))
                        g.DrawLine(pen, rx, ry, rx - p.VX * 1.5f, ry - p.VY * 1.5f);
                }
                else if (p.Kind == 2) // estrela/brilho
                {
                    using (var br = new SolidBrush(c))
                    {
                        g.FillEllipse(br, rx - p.Size, ry - p.Size * 0.25f, p.Size * 2, p.Size * 0.5f);
                        g.FillEllipse(br, rx - p.Size * 0.25f, ry - p.Size, p.Size * 0.5f, p.Size * 2);
                    }
                }
                else // círculo
                    using (var br = new SolidBrush(c))
                        g.FillEllipse(br, rx - p.Size / 2, ry - p.Size / 2, p.Size, p.Size);
            }

            foreach (var ft in floats)
                using (var fnt = new Font("Segoe UI", 11, FontStyle.Bold))
                using (var brsh = new SolidBrush(Color.FromArgb((int)(ft.Alpha * 60), 0, 0, 0)))
                using (var br = new SolidBrush(Color.FromArgb((int)(ft.Alpha * 255), ft.Color)))
                {
                    g.DrawString(ft.Text, fnt, brsh, ft.X + 1, ft.Y + 1);
                    g.DrawString(ft.Text, fnt, br, ft.X, ft.Y);
                }

            // restaura o shake antes do HUD (minimapa não treme)
            g.Restore(shakeState);

            DrawMinimap(g);

            string[] bnames = new string[] { "🌲 Floresta", "🌾 Bosque", "🏕 Cavernas", "⛰ Montanha", "🌋 Covil dos Dragões", "🔥 Abismo Infernal", "❄ Geleira Eterna" };
            string zname = bnames[GetBiome(playerY)] + "  (Zona " + (GetBiome(playerY) + 1) + "/" + NUM_ZONES + ")";
            using (var fntB = new Font("Segoe UI", 10, FontStyle.Bold))
            using (var bsh = new SolidBrush(Color.FromArgb(160, 0, 0, 0)))
            using (var brB = new SolidBrush(Color.FromArgb(230, 235, 215, 150)))
            {
                g.DrawString(zname, fntB, bsh, 7, 7);
                g.DrawString(zname, fntB, brB, 6, 6);
            }
        }

        // Desenha um monstro completo (sombra, alvo, sprite, flash, veneno, barra de vida)
        private void DrawMonsterEntity(Graphics g, Monster mob)
        {
            int msx = (int)Math.Round((mob.RenderX - camX) * TILE_SZ + mob.LungeX);
            int msy = (int)Math.Round((mob.RenderY - camY) * TILE_SZ + mob.OffY2 + mob.LungeY);
            g.FillEllipse(new SolidBrush(Color.FromArgb(60, 0, 0, 0)), msx + 5, msy + TILE_SZ - 6, TILE_SZ - 10, 5);
            if (mob == targetMonster && attacking)
            {
                float aa = 80 + 55 * (float)Math.Sin(tick * 0.3f);
                g.DrawRectangle(new Pen(Color.FromArgb((int)aa, 255, 60, 60), 2),
                    new Rectangle(msx + 1, msy + 1, TILE_SZ - 2, TILE_SZ - 2));
            }
            DrawMob(g, mob, msx, msy);
            if (mob.HitFlash > 0)
            {
                int fa = Math.Min(180, mob.HitFlash * 45);
                g.FillEllipse(new SolidBrush(Color.FromArgb(fa, 255, 255, 255)),
                    msx + 3, msy + 3, TILE_SZ - 6, TILE_SZ - 6);
            }
            if (mob.Poisoned)
                g.FillEllipse(new SolidBrush(Color.FromArgb(70, 60, 200, 40)),
                    msx + 2, msy + 2, TILE_SZ - 4, TILE_SZ - 4);
            DrawMobHpBar(g, mob, msx, msy);
        }

        // ── TILES (7 zonas temáticas) ─────────────────────────────────
        private void DrawFloor(Graphics g, Rectangle r, int biome, int v)
        {
            switch (biome)
            {
                case 0: // Floresta — grama verde
                    {
                        Color[] cs = { Color.FromArgb(42, 75, 28), Color.FromArgb(48, 82, 32), Color.FromArgb(38, 68, 24), Color.FromArgb(52, 88, 36), Color.FromArgb(45, 78, 30) };
                        g.FillRectangle(new SolidBrush(cs[v % cs.Length]), r);
                        if (v == 0) g.FillEllipse(new SolidBrush(Color.FromArgb(55, 50, 42)), r.X + 16, r.Y + 14, 7, 5);
                        if (v == 3) g.FillEllipse(new SolidBrush(Color.FromArgb(170, 195, 60)), r.X + 10, r.Y + 10, 5, 5);
                        g.DrawRectangle(new Pen(Color.FromArgb(12, 0, 0, 0)), r); break;
                    }
                case 1: // Bosque/Campos — capim claro com florzinhas
                    {
                        Color[] cs = { Color.FromArgb(70, 110, 45), Color.FromArgb(78, 120, 50), Color.FromArgb(64, 102, 40), Color.FromArgb(82, 126, 54), Color.FromArgb(74, 114, 48) };
                        g.FillRectangle(new SolidBrush(cs[v % cs.Length]), r);
                        if (v == 1) { g.FillEllipse(new SolidBrush(Color.FromArgb(235, 220, 80)), r.X + 9, r.Y + 9, 4, 4); g.FillEllipse(new SolidBrush(Color.FromArgb(235, 120, 160)), r.X + 17, r.Y + 16, 4, 4); }
                        if (v == 4) using (var p = new Pen(Color.FromArgb(90, 140, 55), 1)) { g.DrawLine(p, r.X + 6, r.Y + TILE_SZ - 3, r.X + 6, r.Y + TILE_SZ - 9); g.DrawLine(p, r.X + 10, r.Y + TILE_SZ - 3, r.X + 10, r.Y + TILE_SZ - 8); }
                        g.DrawRectangle(new Pen(Color.FromArgb(14, 0, 0, 0)), r); break;
                    }
                case 2: // Cavernas — pedra escura
                    {
                        Color[] cs = { Color.FromArgb(48, 44, 40), Color.FromArgb(42, 38, 34), Color.FromArgb(54, 50, 44), Color.FromArgb(40, 36, 32), Color.FromArgb(50, 46, 42) };
                        g.FillRectangle(new SolidBrush(cs[v % cs.Length]), r);
                        if (v == 4) using (var p = new Pen(Color.FromArgb(60, 30, 30), 1)) g.DrawLine(p, r.X + 6, r.Y + 2, r.X + 10, r.Y + TILE_SZ - 2);
                        g.DrawRectangle(new Pen(Color.FromArgb(15, 255, 255, 255)), r); break;
                    }
                case 3: // Montanha de Pedra — rocha cinza
                    {
                        Color[] cs = { Color.FromArgb(85, 78, 70), Color.FromArgb(78, 72, 64), Color.FromArgb(92, 85, 76), Color.FromArgb(80, 74, 66), Color.FromArgb(88, 82, 72) };
                        g.FillRectangle(new SolidBrush(cs[v % cs.Length]), r);
                        if ((r.X / TILE_SZ + r.Y / TILE_SZ) % 2 == 0)
                            using (var p2 = new Pen(Color.FromArgb(65, 58, 50), 1))
                            { g.DrawLine(p2, r.X, r.Y + TILE_SZ / 2, r.Right, r.Y + TILE_SZ / 2); g.DrawLine(p2, r.X + TILE_SZ / 2, r.Y, r.X + TILE_SZ / 2, r.Bottom); }
                        g.DrawRectangle(new Pen(Color.FromArgb(55, 50, 44), 1), r); break;
                    }
                case 4: // Covil dos Dragões — vulcânico com brasas
                    {
                        Color[] cs = { Color.FromArgb(58, 30, 24), Color.FromArgb(50, 26, 20), Color.FromArgb(66, 34, 26), Color.FromArgb(46, 24, 18), Color.FromArgb(60, 30, 22) };
                        g.FillRectangle(new SolidBrush(cs[v % cs.Length]), r);
                        if (v == 2) using (var p = new Pen(Color.FromArgb(220, 90, 20), 1)) { g.DrawLine(p, r.X + 4, r.Y + 6, r.X + 12, r.Y + 16); g.DrawLine(p, r.X + 12, r.Y + 16, r.X + 9, r.Y + 24); }
                        if (v == 5) g.FillEllipse(new SolidBrush(Color.FromArgb(255, 140, 30)), r.X + 14, r.Y + 12, 4, 4);
                        g.DrawRectangle(new Pen(Color.FromArgb(20, 0, 0, 0)), r); break;
                    }
                case 5: // Abismo Infernal — terra negra com lava
                    {
                        Color[] cs = { Color.FromArgb(34, 16, 18), Color.FromArgb(28, 12, 14), Color.FromArgb(40, 18, 20), Color.FromArgb(24, 10, 12), Color.FromArgb(36, 14, 16) };
                        g.FillRectangle(new SolidBrush(cs[v % cs.Length]), r);
                        if (v == 0 || v == 6) using (var p = new Pen(Color.FromArgb(200, 40, 30), 1)) g.DrawLine(p, r.X + 3, r.Y + 20, r.X + TILE_SZ - 3, r.Y + 8);
                        if (v == 3) g.FillEllipse(new SolidBrush(Color.FromArgb(255, 70, 20)), r.X + 11, r.Y + 11, 5, 5);
                        g.DrawRectangle(new Pen(Color.FromArgb(30, 0, 0, 0)), r); break;
                    }
                default: // 6 Geleira — gelo azulado
                    {
                        Color[] cs = { Color.FromArgb(168, 200, 224), Color.FromArgb(180, 210, 232), Color.FromArgb(156, 190, 216), Color.FromArgb(188, 216, 236), Color.FromArgb(172, 204, 228) };
                        g.FillRectangle(new SolidBrush(cs[v % cs.Length]), r);
                        if (v == 2) using (var p = new Pen(Color.FromArgb(120, 150, 180), 1)) { g.DrawLine(p, r.X + 4, r.Y + 4, r.X + 16, r.Y + 12); g.DrawLine(p, r.X + 16, r.Y + 12, r.X + 24, r.Y + 6); }
                        if (v == 5) g.FillEllipse(new SolidBrush(Color.FromArgb(230, 245, 255)), r.X + 12, r.Y + 14, 4, 4);
                        g.DrawRectangle(new Pen(Color.FromArgb(40, 120, 150, 190)), r); break;
                    }
            }
        }

        private void DrawWall(Graphics g, Rectangle r, int biome, int v, int wx, int wy)
        {
            switch (biome)
            {
                case 0: // árvore
                    g.FillRectangle(new SolidBrush(Color.FromArgb(55, 38, 20)), new Rectangle(r.X + 10, r.Y + 14, 8, TILE_SZ - 14));
                    g.FillEllipse(new SolidBrush(v % 2 == 0 ? Color.FromArgb(20, 80, 20) : Color.FromArgb(24, 90, 22)), new Rectangle(r.X + 2, r.Y, TILE_SZ - 4, TILE_SZ - 8));
                    g.FillEllipse(new SolidBrush(Color.FromArgb(40, 120, 30)), new Rectangle(r.X + 5, r.Y + 2, TILE_SZ - 10, TILE_SZ - 12)); break;
                case 1: // arbusto/árvore clara
                    g.FillRectangle(new SolidBrush(Color.FromArgb(80, 55, 28)), new Rectangle(r.X + 11, r.Y + 16, 6, TILE_SZ - 16));
                    g.FillEllipse(new SolidBrush(v % 2 == 0 ? Color.FromArgb(46, 110, 40) : Color.FromArgb(54, 124, 46)), new Rectangle(r.X + 2, r.Y + 1, TILE_SZ - 4, TILE_SZ - 8));
                    g.FillEllipse(new SolidBrush(Color.FromArgb(70, 150, 60)), new Rectangle(r.X + 6, r.Y + 3, TILE_SZ - 12, TILE_SZ - 14)); break;
                case 2: // rocha de caverna
                    g.FillRectangle(new SolidBrush(v % 2 == 0 ? Color.FromArgb(55, 50, 44) : Color.FromArgb(45, 40, 34)), r);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(70, 65, 58)), new Rectangle(r.X + 2, r.Y + 2, TILE_SZ - 4, TILE_SZ - 4)); break;
                case 3: // bloco de pedra
                    g.FillRectangle(new SolidBrush(v % 2 == 0 ? Color.FromArgb(95, 88, 80) : Color.FromArgb(80, 74, 66)), r);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(108, 100, 90)), new Rectangle(r.X + 2, r.Y + 2, TILE_SZ - 4, TILE_SZ - 4));
                    using (var p = new Pen(Color.FromArgb(68, 62, 54), 1)) { g.DrawLine(p, r.X, r.Y, r.Right - 1, r.Y); g.DrawLine(p, r.X, r.Y, r.X, r.Bottom - 1); }
                    break;
                case 4: // rocha vulcânica com veio de lava
                    g.FillRectangle(new SolidBrush(v % 2 == 0 ? Color.FromArgb(58, 34, 28) : Color.FromArgb(48, 28, 22)), r);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(72, 42, 32)), new Rectangle(r.X + 2, r.Y + 2, TILE_SZ - 4, TILE_SZ - 4));
                    using (var p = new Pen(Color.FromArgb(230, 90, 20), 1)) g.DrawLine(p, r.X + 4, r.Bottom - 4, r.Right - 6, r.Y + 5); break;
                case 5: // pilar infernal
                    g.FillRectangle(new SolidBrush(v % 2 == 0 ? Color.FromArgb(40, 18, 20) : Color.FromArgb(30, 12, 14)), r);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(56, 24, 26)), new Rectangle(r.X + 2, r.Y + 2, TILE_SZ - 4, TILE_SZ - 4));
                    using (var p = new Pen(Color.FromArgb(220, 50, 30), 1)) { g.DrawLine(p, r.X + TILE_SZ / 2, r.Y + 3, r.X + TILE_SZ / 2, r.Bottom - 3); } break;
                default: // 6 bloco de gelo
                    g.FillRectangle(new SolidBrush(v % 2 == 0 ? Color.FromArgb(150, 185, 215) : Color.FromArgb(135, 172, 204)), r);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(190, 220, 240)), new Rectangle(r.X + 2, r.Y + 2, TILE_SZ - 4, TILE_SZ - 4));
                    using (var p = new Pen(Color.FromArgb(120, 235, 248, 255), 1)) { g.DrawLine(p, r.X + 3, r.Y + 3, r.Right - 5, r.Y + 3); g.DrawLine(p, r.X + 3, r.Y + 3, r.X + 3, r.Bottom - 5); }
                    break;
            }
        }

        private void DrawGroundItem(Graphics g, GroundItem gi, int sx, int sy)
        {
            if (gi.GoldAmt > 0)
            {
                float pulse = (float)(0.85 + 0.15 * Math.Sin(tick * 0.2));
                int sz = (int)(TILE_SZ * 0.44 * pulse), ox = sx + (TILE_SZ - sz) / 2, oy = sy + (TILE_SZ - sz) / 2;
                g.FillEllipse(new SolidBrush(Color.FromArgb(225, 185, 25)), ox, oy, sz, sz);
                g.DrawEllipse(new Pen(Color.White, 1), ox, oy, sz, sz); return;
            }
            if (gi.PetType != null)
            {
                float pulse = (float)(0.8 + 0.2 * Math.Sin(tick * 0.25));
                int sz = (int)(TILE_SZ * 0.55 * pulse), ox = sx + (TILE_SZ - sz) / 2, oy = sy + (TILE_SZ - sz) / 2;
                Color pc = gi.PetType == "LOBO" ? Color.FromArgb(200, 160, 70) : Color.FromArgb(180, 70, 240);
                g.FillEllipse(new SolidBrush(pc), ox, oy, sz, sz);
                g.DrawEllipse(new Pen(Color.White, 1.5f), ox, oy, sz, sz); return;
            }
            Color[] rarC = new Color[] { Color.FromArgb(160, 120, 30), Color.FromArgb(50, 110, 220), Color.FromArgb(160, 50, 210), Color.FromArgb(215, 40, 40) };
            float p2 = (float)(0.85 + 0.15 * Math.Sin(tick * 0.2));
            int s2 = (int)(TILE_SZ * 0.52 * p2), ox2 = sx + (TILE_SZ - s2) / 2, oy2 = sy + (TILE_SZ - s2) / 2;
            DrawItemSprite(g, gi.Slot, ox2, oy2, s2, rarC[gi.Rarity], gi.Rarity);
        }

        private void DrawItemSprite(Graphics g, string slot, int x, int y, int sz, Color rc, int rar)
        {
            // brilho de raridade ao redor (raro/épico/vermelho)
            if (rar >= 1)
            {
                Color glow = rar == 3 ? Color.FromArgb(90, 230, 40, 40) : rar == 2 ? Color.FromArgb(70, 200, 90, 230) : Color.FromArgb(50, 70, 150, 230);
                using (var gb = new SolidBrush(glow))
                    g.FillEllipse(gb, x - 3, y - 3, sz + 6, sz + 6);
            }
            // painel de fundo com gradiente diagonal
            using (var br = new LinearGradientBrush(new Rectangle(x, y, sz, sz),
                Color.FromArgb(Math.Min(255, rc.R + 30), Math.Min(255, rc.G + 30), Math.Min(255, rc.B + 30)),
                Color.FromArgb(rc.R / 3, rc.G / 3, rc.B / 3), LinearGradientMode.ForwardDiagonal))
                g.FillRectangle(br, x, y, sz, sz);
            // reflexo superior
            g.FillRectangle(new SolidBrush(Color.FromArgb(45, 255, 255, 255)), x + 1, y + 1, sz - 2, sz / 3);
            g.DrawRectangle(new Pen(rc, 1.5f), x, y, sz, sz);

            int cx = x + sz / 2, cy = y + sz / 2;
            Color gemC = rar == 3 ? Color.FromArgb(255, 90, 70) : rar == 2 ? Color.FromArgb(230, 120, 255) : rar == 1 ? Color.FromArgb(120, 190, 255) : Color.FromArgb(255, 230, 140);
            switch (slot)
            {
                case "Arco":
                    using (var pb = new Pen(Color.FromArgb(150, 100, 40), 2))
                        g.DrawArc(pb, x + 5, y + 3, sz - 8, sz - 6, 290, 140);
                    g.DrawLine(new Pen(Color.FromArgb(235, 230, 220), 1), x + sz - 7, y + 5, x + 7, y + sz - 5); // corda
                    g.DrawLine(new Pen(gemC, 1.5f), cx - 3, cy, cx + sz / 3, cy); // flecha
                    g.FillPolygon(new SolidBrush(gemC), new Point[] { new Point(cx + sz / 3 + 3, cy), new Point(cx + sz / 3 - 2, cy - 3), new Point(cx + sz / 3 - 2, cy + 3) }); break;
                case "Espada":
                    using (var blade = new LinearGradientBrush(new Rectangle(cx - 2, y + 2, 4, sz - 6), Color.White, Color.FromArgb(120, 130, 145), LinearGradientMode.Horizontal))
                        g.FillRectangle(blade, cx - 2, y + 3, 4, sz - 12);
                    g.DrawLine(new Pen(Color.FromArgb(230, 240, 255), 1), cx, y + 3, cx, y + sz - 9); // gume brilhante
                    g.FillRectangle(new SolidBrush(Color.FromArgb(180, 140, 40)), x + 4, cy + sz / 4 - 2, sz - 8, 3); // guarda
                    g.FillRectangle(new SolidBrush(Color.FromArgb(150, 90, 30)), cx - 1, cy + sz / 4, 3, sz / 4); // cabo
                    g.FillEllipse(new SolidBrush(gemC), cx - 2, y + sz - 6, 4, 4); break;
                case "Escudo":
                    var pts = new Point[] { new Point(cx, y + 3), new Point(x + sz - 4, cy - 3), new Point(cx, y + sz - 3), new Point(x + 4, cy - 3) };
                    using (var sbr = new LinearGradientBrush(new Rectangle(x, y, sz, sz), Color.FromArgb(170, 175, 185), Color.FromArgb(90, 95, 105), LinearGradientMode.Vertical))
                        g.FillPolygon(sbr, pts);
                    g.DrawPolygon(new Pen(Color.FromArgb(220, 225, 235), 1.5f), pts);
                    g.FillEllipse(new SolidBrush(gemC), cx - 3, cy - 5, 6, 6); break;
                case "Capacete":
                    using (var hb = new LinearGradientBrush(new Rectangle(x + 2, y + 2, sz - 4, sz - 4), Color.FromArgb(180, 185, 195), Color.FromArgb(90, 95, 105), LinearGradientMode.Vertical))
                        g.FillEllipse(hb, x + 3, y + 3, sz - 6, sz - 6);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(30, 28, 26)), x + 5, cy - 1, sz - 10, 4); // visor
                    g.DrawArc(new Pen(Color.FromArgb(220, 225, 235), 1), x + 4, y + 4, sz - 8, sz - 8, 180, 120); break;
                case "Roupa":
                    using (var cbr = new LinearGradientBrush(new Rectangle(x + 3, y + 3, sz - 6, sz - 6), Color.FromArgb(80, 130, 210), Color.FromArgb(40, 70, 140), LinearGradientMode.Vertical))
                        g.FillRectangle(cbr, x + 4, cy - 3, sz - 8, sz / 2);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(90, 140, 220)), x + 4, y + 3, sz - 8, cy - y - 2);
                    g.FillRectangle(new SolidBrush(gemC), cx - 1, cy, 2, sz / 3); break;
                case "Luva":
                    g.FillEllipse(new SolidBrush(Color.FromArgb(150, 138, 120)), x + 3, y + 4, sz - 6, sz - 7);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(170, 158, 138)), x + 4, y + 3, sz - 8, 4);
                    g.DrawArc(new Pen(Color.FromArgb(200, 190, 170), 1), x + 4, y + 5, sz - 8, sz - 9, 180, 180); break;
                case "Bota":
                    g.FillRectangle(new SolidBrush(Color.FromArgb(110, 78, 35)), cx - sz / 5, y + 4, sz / 3, sz / 2);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(130, 92, 45)), x + 3, cy, sz - 6, sz / 2 - 2);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(60, 42, 20)), x + 3, y + sz - 6, sz - 6, 4); break;
                case "Anel":
                    using (var rp = new Pen(Color.FromArgb(230, 200, 90), 3))
                        g.DrawEllipse(rp, x + 5, y + 6, sz - 10, sz - 10);
                    g.FillEllipse(new SolidBrush(gemC), cx - 3, y + 3, 7, 7);
                    g.FillEllipse(Brushes.White, cx - 1, y + 4, 2, 2); break;
                case "Colar":
                    using (var np = new Pen(Color.FromArgb(220, 200, 120), 2))
                        g.DrawArc(np, x + 4, y + 3, sz - 8, sz - 6, 20, 140);
                    g.FillEllipse(new SolidBrush(gemC), cx - 4, y + sz - 12, 8, 8);
                    g.FillEllipse(Brushes.White, cx - 2, y + sz - 11, 3, 3); break;
            }
            // moldura de raridade + faísca de canto
            if (rar == 3)
            {
                g.DrawRectangle(new Pen(Color.FromArgb(200, 255, 70, 60), 2), x, y, sz, sz);
                g.FillEllipse(Brushes.White, x + sz - 6, y + 2, 3, 3);
            }
            else if (rar == 2)
            {
                g.DrawRectangle(new Pen(Color.FromArgb(160, 230, 140, 255), 1), x, y, sz, sz);
                g.FillEllipse(Brushes.White, x + sz - 6, y + 2, 3, 3);
            }
            else if (rar == 1)
                g.DrawRectangle(new Pen(Color.FromArgb(120, 150, 200, 255), 1), x, y, sz, sz);
        }

        private void DrawMobHpBar(Graphics g, Monster m, int sx, int sy)
        {
            int bw = TILE_SZ - 4;
            g.FillRectangle(new SolidBrush(Color.FromArgb(55, 8, 8)), sx + 2, sy - 5, bw, 4);
            float r = (float)m.Hp / m.MaxHp;
            Color hc = r > 0.5f ? Color.FromArgb(55, 195, 55) : r > 0.25f ? Color.FromArgb(215, 175, 25) : Color.FromArgb(215, 45, 25);
            g.FillRectangle(new SolidBrush(hc), sx + 2, sy - 5, (int)(bw * Math.Max(0f, r)), 4);
        }

        private void DrawMinimap(Graphics g)
        {
            int mw = 160, mh = 160, mx = canvas.Width - mw - 6, my = canvas.Height - mh - 6;
            g.FillRectangle(new SolidBrush(Color.FromArgb(150, 10, 8, 6)), mx, my, mw, mh);
            float sx2 = (float)mw / WORLD_W, sy2 = (float)mh / WORLD_H;
            // faixas de zona ao fundo
            Color[] zc = {
                Color.FromArgb(70, 50, 90, 35), Color.FromArgb(70, 70, 110, 45), Color.FromArgb(70, 50, 46, 40),
                Color.FromArgb(70, 90, 84, 74), Color.FromArgb(70, 80, 36, 28), Color.FromArgb(80, 50, 18, 20),
                Color.FromArgb(80, 150, 185, 215) };
            for (int z = 0; z < NUM_ZONES; z++)
                g.FillRectangle(new SolidBrush(zc[z]), mx, my + (int)(z * ZONE_H * sy2), mw, (int)Math.Ceiling(ZONE_H * sy2));
            g.DrawRectangle(new Pen(Color.FromArgb(90, 75, 55), 1), mx, my, mw, mh);
            for (int y = 0; y < WORLD_H; y++)
                for (int x = 0; x < WORLD_W; x++)
                    if (map[y, x] == '#')
                        g.FillRectangle(new SolidBrush(Color.FromArgb(60, 30, 25, 20)),
                            mx + (int)(x * sx2), my + (int)(y * sy2), Math.Max(1, (int)sx2), Math.Max(1, (int)sy2));
            foreach (var m in monsters)
            {
                Color mc = m.Type == "GiganteGelo" ? Color.FromArgb(120, 220, 255) :
                         m.Type == "Demonio" ? Color.FromArgb(255, 40, 40) :
                         m.Type == "Esqueleto" ? Color.FromArgb(230, 230, 230) :
                         m.Type == "DarkDragao" ? Color.FromArgb(180, 0, 255) :
                         m.Type == "Dragao" ? Color.Red :
                         m.Type == "Cyclops" || m.Type == "Golem" ? Color.OrangeRed :
                         m.Type == "Orc" || m.Type == "Minotauro" ? Color.Orange : Color.FromArgb(195, 175, 100);
                g.FillRectangle(new SolidBrush(mc), (int)(mx + m.X * sx2), (int)(my + m.Y * sy2), 2, 2);
            }
            g.DrawRectangle(new Pen(Color.FromArgb(160, 255, 245, 100), 1),
                mx + (int)(camX * sx2), my + (int)(camY * sy2), (int)(VIEW_C * sx2), (int)(VIEW_R * sy2));
            g.FillEllipse(Brushes.Cyan, mx + (int)(playerX * sx2) - 1, my + (int)(playerY * sy2) - 1, 4, 4);
        }

        // ── SPRITES MONSTROS ─────────────────────────────────────────
        private void DrawMob(Graphics g, Monster m, int px, int py)
        {
            int t = TILE_SZ;
            switch (m.Type)
            {
                case "Rato":
                    g.FillEllipse(new SolidBrush(Color.FromArgb(138, 128, 118)), px + 4, py + 8, t - 8, t - 10);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(152, 142, 132)), px + 8, py + 4, t - 14, t - 14);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(208, 158, 158)), px + 3, py + 2, 7, 8);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(208, 158, 158)), px + t - 10, py + 2, 7, 8);
                    g.FillEllipse(Brushes.Black, px + 9, py + 8, 3, 3); g.FillEllipse(Brushes.Black, px + t - 12, py + 8, 3, 3);
                    g.DrawArc(new Pen(Color.FromArgb(175, 135, 125), 2), px + t - 6, py + 14, 10, 10, 180, 200); break;
                case "Morcego":
                    g.FillEllipse(new SolidBrush(Color.FromArgb(55, 36, 76)), px + 1, py + 6, 10, 14);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(55, 36, 76)), px + t - 11, py + 6, 10, 14);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(76, 52, 98)), px + 7, py + 7, t - 14, t - 12);
                    g.FillPolygon(new SolidBrush(Color.FromArgb(76, 52, 98)), new Point[] { new Point(px + 8, py + 6), new Point(px + 6, py + 1), new Point(px + 11, py + 5) });
                    g.FillPolygon(new SolidBrush(Color.FromArgb(76, 52, 98)), new Point[] { new Point(px + t - 9, py + 6), new Point(px + t - 7, py + 1), new Point(px + t - 12, py + 5) });
                    g.FillEllipse(new SolidBrush(Color.FromArgb(250, 45, 45)), px + 9, py + 10, 3, 3);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(250, 45, 45)), px + t - 12, py + 10, 3, 3); break;
                case "Cobra":
                    using (var pb = new Pen(Color.FromArgb(55, 135, 35), 7)) { pb.StartCap = pb.EndCap = LineCap.Round; g.DrawArc(pb, px + 3, py + 6, t - 8, t - 10, 0, 300); }
                    g.FillEllipse(new SolidBrush(Color.FromArgb(65, 155, 40)), px + 10, py + 3, 10, 9);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(235, 195, 0)), px + 11, py + 4, 3, 3);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(235, 195, 0)), px + 16, py + 4, 3, 3);
                    g.DrawLine(new Pen(Color.Red, 1), px + 14, py + 12, px + 13, py + 15);
                    g.DrawLine(new Pen(Color.Red, 1), px + 14, py + 12, px + 15, py + 15); break;
                case "Lobo":
                    g.FillEllipse(new SolidBrush(Color.FromArgb(118, 108, 88)), px + 3, py + 8, t - 6, t - 10);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(138, 126, 102)), px + 6, py + 2, t - 10, t - 10);
                    g.FillPolygon(new SolidBrush(Color.FromArgb(138, 126, 102)), new Point[] { new Point(px + 7, py + 6), new Point(px + 5, py), new Point(px + 11, py + 4) });
                    g.FillPolygon(new SolidBrush(Color.FromArgb(138, 126, 102)), new Point[] { new Point(px + t - 8, py + 6), new Point(px + t - 6, py), new Point(px + t - 12, py + 4) });
                    g.FillEllipse(new SolidBrush(Color.FromArgb(250, 195, 0)), px + 8, py + 7, 4, 4);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(250, 195, 0)), px + t - 12, py + 7, 4, 4); break;
                case "Orc":
                    using (var br = new LinearGradientBrush(new Rectangle(px + 3, py + 10, t - 6, t - 10), Color.FromArgb(48, 118, 38), Color.FromArgb(28, 78, 18), LinearGradientMode.Vertical))
                        g.FillRectangle(br, px + 3, py + 10, t - 6, t - 10);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(58, 138, 43)), px + 5, py + 2, t - 10, t - 10);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(215, 25, 15)), px + 7, py + 7, 5, 5);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(215, 25, 15)), px + t - 12, py + 7, 5, 5);
                    g.FillRectangle(Brushes.Ivory, px + 9, py + 18, 3, 5); g.FillRectangle(Brushes.Ivory, px + t - 12, py + 18, 3, 5);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(98, 88, 78)), px + 4, py, t - 8, 8); break;
                case "Minotauro":
                    g.FillRectangle(new SolidBrush(Color.FromArgb(98, 58, 28)), px + 3, py + 10, t - 6, t - 10);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(118, 73, 38)), px + 5, py + 2, t - 10, t - 8);
                    g.DrawLine(new Pen(Color.FromArgb(175, 138, 58), 3), px + 7, py + 2, px + 3, py - 4);
                    g.DrawLine(new Pen(Color.FromArgb(175, 138, 58), 3), px + t - 7, py + 2, px + t - 3, py - 4);
                    g.FillEllipse(Brushes.Red, px + 8, py + 6, 4, 4); g.FillEllipse(Brushes.Red, px + t - 12, py + 6, 4, 4);
                    g.DrawLine(new Pen(Color.Gray, 2), px + t - 2, py + 8, px + t - 2, py + t - 2);
                    g.FillRectangle(new SolidBrush(Color.Silver), px + t - 5, py + 6, 6, 8); break;
                case "Cyclops":
                    g.FillRectangle(new SolidBrush(Color.FromArgb(78, 98, 58)), px + 2, py + 8, t - 4, t - 8);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(88, 108, 63)), px + 4, py + 1, t - 8, t - 6);
                    g.FillEllipse(Brushes.White, px + 8, py + 5, t - 16, t - 16);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(0, 175, 250)), px + 10, py + 7, t - 20, t - 20);
                    g.FillEllipse(Brushes.Black, px + 12, py + 9, t - 24, t - 24);
                    g.DrawLine(new Pen(Color.FromArgb(115, 75, 35), 4), px - 1, py + 4, px + 4, py + t); break;
                case "Golem":
                    using (var br2 = new LinearGradientBrush(new Rectangle(px + 1, py + 1, t - 2, t - 2), Color.FromArgb(118, 113, 102), Color.FromArgb(68, 62, 56), LinearGradientMode.ForwardDiagonal))
                        g.FillRectangle(br2, px + 1, py + 1, t - 2, t - 2);
                    g.DrawLine(new Pen(Color.FromArgb(48, 43, 36), 1), px + 6, py + 4, px + 14, py + 18);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(250, 95, 0)), px + 7, py + 8, 5, 5);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(250, 95, 0)), px + t - 12, py + 8, 5, 5); break;
                case "Dragao":
                    using (var brD = new LinearGradientBrush(new Rectangle(px, py, t, t), Color.FromArgb(175, 28, 8), Color.FromArgb(78, 8, 0), LinearGradientMode.Vertical))
                        g.FillRectangle(brD, px + 1, py + 4, t - 2, t - 4);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(195, 38, 8)), px + 4, py + 1, t - 8, t - 10);
                    g.FillPolygon(new SolidBrush(Color.FromArgb(138, 18, 4)), new Point[] { new Point(px + 2, py + 6), new Point(px - 4, py), new Point(px + 8, py + 10) });
                    g.FillPolygon(new SolidBrush(Color.FromArgb(138, 18, 4)), new Point[] { new Point(px + t - 2, py + 6), new Point(px + t + 4, py), new Point(px + t - 8, py + 10) });
                    g.FillEllipse(new SolidBrush(Color.FromArgb(250, 215, 0)), px + 7, py + 5, 5, 5);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(250, 215, 0)), px + t - 12, py + 5, 5, 5);
                    if (tick % 4 < 2) g.FillEllipse(new SolidBrush(Color.FromArgb(195, 250, 115, 0)), px + t / 2 - 2, py + t - 8, 8, 6); break;
                case "DarkDragao":
                    using (var brDD = new LinearGradientBrush(new Rectangle(px, py, t, t), Color.FromArgb(60, 0, 80), Color.FromArgb(10, 0, 20), LinearGradientMode.Vertical))
                        g.FillRectangle(brDD, px, py + 2, t, t - 2);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(80, 0, 100)), px + 3, py, t - 6, t - 8);
                    g.FillPolygon(new SolidBrush(Color.FromArgb(100, 0, 130)), new Point[] { new Point(px, py + 4), new Point(px - 7, py - 2), new Point(px + 6, py + 12) });
                    g.FillPolygon(new SolidBrush(Color.FromArgb(100, 0, 130)), new Point[] { new Point(px + t, py + 4), new Point(px + t + 7, py - 2), new Point(px + t - 6, py + 12) });
                    g.FillEllipse(Brushes.White, px + 7, py + 5, 6, 6); g.FillEllipse(Brushes.White, px + t - 13, py + 5, 6, 6);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(180, 0, 255)), px + 8, py + 6, 4, 4);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(180, 0, 255)), px + t - 12, py + 6, 4, 4);
                    float aura = (float)(0.3 + 0.2 * Math.Sin(tick * 0.25));
                    g.DrawRectangle(new Pen(Color.FromArgb((int)(aura * 255), 150, 0, 200), 2), new Rectangle(px - 2, py - 2, t + 4, t + 4));
                    if (tick % 3 < 2) g.FillEllipse(new SolidBrush(Color.FromArgb(180, 160, 0, 220)), px + t / 2 - 3, py + t - 8, 10, 7); break;
                case "Urso":
                    using (var brU = new LinearGradientBrush(new Rectangle(px + 2, py + 6, t - 4, t - 6), Color.FromArgb(110, 72, 40), Color.FromArgb(72, 46, 24), LinearGradientMode.Vertical))
                        g.FillEllipse(brU, px + 2, py + 6, t - 4, t - 6);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(120, 80, 46)), px + 5, py + 2, t - 10, t - 10);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(90, 58, 32)), px + 3, py, 6, 6);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(90, 58, 32)), px + t - 9, py, 6, 6);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(60, 40, 24)), px + 10, py + 9, t - 20, t - 16);
                    g.FillEllipse(Brushes.Black, px + 8, py + 6, 3, 3); g.FillEllipse(Brushes.Black, px + t - 11, py + 6, 3, 3);
                    g.FillEllipse(Brushes.Black, px + t / 2 - 2, py + 11, 4, 3); break;
                case "Esqueleto": // Esqueleto Demoníaco
                    using (var brE = new LinearGradientBrush(new Rectangle(px + 3, py + 8, t - 6, t - 8), Color.FromArgb(70, 20, 24), Color.FromArgb(30, 8, 10), LinearGradientMode.Vertical))
                        g.FillRectangle(brE, px + 5, py + 9, t - 10, t - 9);
                    // costelas
                    using (var pr = new Pen(Color.FromArgb(220, 215, 200), 1)) { g.DrawLine(pr, px + 7, py + 12, px + t - 7, py + 12); g.DrawLine(pr, px + 7, py + 16, px + t - 7, py + 16); g.DrawLine(pr, px + 8, py + 20, px + t - 8, py + 20); }
                    // crânio
                    g.FillEllipse(new SolidBrush(Color.FromArgb(225, 220, 205)), px + 6, py + 1, t - 12, t - 13);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(220, 30, 20)), px + 9, py + 5, 3, 3);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(220, 30, 20)), px + t - 12, py + 5, 3, 3);
                    // chifres
                    using (var pc = new Pen(Color.FromArgb(160, 40, 40), 2)) { g.DrawLine(pc, px + 7, py + 2, px + 3, py - 4); g.DrawLine(pc, px + t - 7, py + 2, px + t - 3, py - 4); }
                    float ea = (float)(0.3 + 0.25 * Math.Sin(tick * 0.3));
                    g.DrawRectangle(new Pen(Color.FromArgb((int)(ea * 255), 200, 30, 30), 2), new Rectangle(px - 2, py - 2, t + 4, t + 4)); break;
                case "Demonio":
                    using (var brDm = new LinearGradientBrush(new Rectangle(px, py + 2, t, t - 2), Color.FromArgb(150, 20, 18), Color.FromArgb(70, 6, 6), LinearGradientMode.Vertical))
                        g.FillRectangle(brDm, px + 1, py + 4, t - 2, t - 4);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(170, 30, 22)), px + 4, py + 1, t - 8, t - 9);
                    // asas
                    g.FillPolygon(new SolidBrush(Color.FromArgb(90, 12, 10)), new Point[] { new Point(px + 2, py + 8), new Point(px - 8, py + 2), new Point(px - 3, py + 16) });
                    g.FillPolygon(new SolidBrush(Color.FromArgb(90, 12, 10)), new Point[] { new Point(px + t - 2, py + 8), new Point(px + t + 8, py + 2), new Point(px + t + 3, py + 16) });
                    // chifres grandes
                    using (var ph = new Pen(Color.FromArgb(40, 20, 20), 3)) { g.DrawLine(ph, px + 7, py + 3, px + 2, py - 6); g.DrawLine(ph, px + t - 7, py + 3, px + t - 2, py - 6); }
                    g.FillEllipse(new SolidBrush(Color.FromArgb(255, 220, 40)), px + 8, py + 6, 4, 4);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(255, 220, 40)), px + t - 12, py + 6, 4, 4);
                    g.FillRectangle(Brushes.White, px + 10, py + 14, 2, 4); g.FillRectangle(Brushes.White, px + t - 12, py + 14, 2, 4);
                    float da = (float)(0.4 + 0.3 * Math.Sin(tick * 0.3));
                    g.DrawRectangle(new Pen(Color.FromArgb((int)(da * 255), 255, 60, 20), 2), new Rectangle(px - 3, py - 3, t + 6, t + 6));
                    if (tick % 3 < 2) g.FillEllipse(new SolidBrush(Color.FromArgb(180, 255, 90, 20)), px + t / 2 - 3, py + t - 8, 10, 7); break;
                case "GiganteGelo":
                    using (var brG = new LinearGradientBrush(new Rectangle(px, py + 1, t, t - 1), Color.FromArgb(150, 200, 235), Color.FromArgb(80, 130, 180), LinearGradientMode.Vertical))
                        g.FillRectangle(brG, px, py + 3, t, t - 3);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(180, 220, 245)), px + 3, py, t - 6, t - 8);
                    // cristais de gelo nos ombros
                    g.FillPolygon(new SolidBrush(Color.FromArgb(225, 245, 255)), new Point[] { new Point(px + 1, py + 8), new Point(px - 3, py - 2), new Point(px + 5, py + 6) });
                    g.FillPolygon(new SolidBrush(Color.FromArgb(225, 245, 255)), new Point[] { new Point(px + t - 1, py + 8), new Point(px + t + 3, py - 2), new Point(px + t - 5, py + 6) });
                    g.FillEllipse(new SolidBrush(Color.FromArgb(20, 90, 160)), px + 8, py + 6, 4, 4);
                    g.FillEllipse(new SolidBrush(Color.FromArgb(20, 90, 160)), px + t - 12, py + 6, 4, 4);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(230, 248, 255)), px + 9, py + 16, 3, 5); g.FillRectangle(new SolidBrush(Color.FromArgb(230, 248, 255)), px + t - 12, py + 16, 3, 5);
                    float ga = (float)(0.35 + 0.25 * Math.Sin(tick * 0.2));
                    g.DrawRectangle(new Pen(Color.FromArgb((int)(ga * 255), 150, 230, 255), 2), new Rectangle(px - 3, py - 3, t + 6, t + 6)); break;
            }
        }

        // Nível de equipamento de elite: 0 nenhum, 1 bom (azul), 2 lendário (dourado)
        private int EliteTier()
        {
            int epic = 0, total = 0;
            foreach (var it in equipped.Values)
            {
                if (it.Rarity == 2) epic++;
                total += it.BonusAtk + it.BonusDef + it.BonusMAtk;
            }
            if (epic >= 4 || total >= 250) return 2;
            if (epic >= 2 || total >= 120) return 1;
            return 0;
        }

        // ── Atributos totais (base + equipamento) ──
        private int TotalAtk() { int b = 0; foreach (var it in equipped.Values) b += it.BonusAtk; return playerBaseAtk + b; }
        private int TotalDef() { int b = 0; foreach (var it in equipped.Values) b += it.BonusDef; return playerDef + b; }
        private int TotalMAtk() { int b = 0; foreach (var it in equipped.Values) b += it.BonusMAtk; return b; }

        // cor base por raridade (0 comum, 1 raro, 2 épico, 3 vermelho)
        private Color RarColor(int rar)
            => rar == 3 ? Color.FromArgb(200, 50, 40)
             : rar == 2 ? Color.FromArgb(160, 50, 210)
             : rar == 1 ? Color.FromArgb(50, 110, 220)
             : Color.FromArgb(160, 120, 30);

        // arco equipado? (ocupa a mão direita e bloqueia a esquerda)
        private bool IsBowEquipped()
            => equipped.ContainsKey("MaoDireita") && equipped["MaoDireita"].Slot == "Arco";

        // alcance do ataque básico: 1 (corpo a corpo) ou 5 (arco)
        private int AttackRange() => IsBowEquipped() ? 5 : 1;

        private void DrawEliteAura(Graphics g, int px, int py)
        {
            int tier = EliteTier();
            if (tier == 0) return;
            int t = TILE_SZ;
            float pulse = (float)(0.6 + 0.4 * Math.Sin(tick * 0.12));
            Color core = tier == 2 ? Color.FromArgb(255, 215, 70) : Color.FromArgb(120, 200, 255);
            // halos concêntricos
            for (int i = 3; i >= 1; i--)
            {
                int a = (int)(pulse * (tier == 2 ? 60 : 45) / i);
                int grow = i * 5;
                using (var br = new SolidBrush(Color.FromArgb(a, core)))
                    g.FillEllipse(br, px - grow, py - grow + 2, t + grow * 2, t + grow * 2);
            }
            // anel rúnico girando
            using (var pen = new Pen(Color.FromArgb((int)(pulse * 150), core), 2f))
            {
                int rr = t / 2 + 4;
                int cx = px + t / 2, cy = py + t / 2 + 2;
                for (int k = 0; k < 6; k++)
                {
                    double ang = tick * 0.05 + k * Math.PI / 3;
                    float ax = cx + (float)Math.Cos(ang) * rr;
                    float ay = cy + (float)Math.Sin(ang) * rr * 0.5f;
                    g.FillEllipse(new SolidBrush(Color.FromArgb((int)(pulse * 200), core)), ax - 1.5f, ay - 1.5f, 3, 3);
                }
            }
        }

        private void DrawPlayer(Graphics g, int px, int py)
        {
            int t = TILE_SZ;
            int tier = EliteTier();
            // swing das pernas durante a caminhada
            bool moving = Math.Abs(playerRenderX - playerX) > 0.02f || Math.Abs(playerRenderY - playerY) > 0.02f;
            float swing = moving ? (float)Math.Sin(playerWalkPhase) * 3f : 0f;

            g.FillEllipse(new SolidBrush(Color.FromArgb(55, 0, 0, 0)), px + 4, py + t - 6, t - 8, 5);

            // pernas (animadas)
            using (var legBr = new SolidBrush(Color.FromArgb(70, 50, 25)))
            {
                g.FillRectangle(legBr, px + 8, (int)(py + t - 8 + swing), 4, 7);
                g.FillRectangle(legBr, px + t - 12, (int)(py + t - 8 - swing), 4, 7);
            }

            // armadura do tronco (cor varia com elite)
            Color armTop = tier == 2 ? Color.FromArgb(225, 190, 70) : tier == 1 ? Color.FromArgb(80, 150, 230) : Color.FromArgb(48, 98, 198);
            Color armBot = tier == 2 ? Color.FromArgb(150, 110, 20) : tier == 1 ? Color.FromArgb(20, 70, 150) : Color.FromArgb(18, 48, 128);
            using (var br = new LinearGradientBrush(new Rectangle(px + 3, py + 10, t - 6, t - 10), armTop, armBot, LinearGradientMode.Vertical))
                g.FillRectangle(br, px + 3, py + 10, t - 6, t - 9);
            // brilho/peitoral
            g.FillRectangle(new SolidBrush(Color.FromArgb(60, 255, 255, 255)), px + 6, py + 12, 3, t - 14);

            // ombros / luvas
            g.FillEllipse(new SolidBrush(Color.FromArgb(138, 128, 118)), px + 1, py + 11, 6, 6);
            g.FillEllipse(new SolidBrush(Color.FromArgb(138, 128, 118)), px + t - 7, py + 11, 6, 6);

            // capacete
            var hr = new Rectangle(px + 5, py + 2, t - 10, t - 10);
            using (var br2 = new LinearGradientBrush(hr, Color.FromArgb(198, 188, 178), Color.FromArgb(108, 98, 88), LinearGradientMode.Vertical))
                g.FillEllipse(br2, hr);
            g.DrawEllipse(new Pen(Color.FromArgb(78, 72, 65), 1), hr);
            // visor
            g.FillRectangle(new SolidBrush(Color.FromArgb(18, 13, 8)), px + 8, py + 9, t - 16, 5);
            // olhos brilhantes na direção do movimento
            int eyeShift = playerFacing == 2 ? -2 : playerFacing == 3 ? 2 : 0;
            using (var eb = new SolidBrush(Color.FromArgb(120, 220, 255)))
            {
                g.FillEllipse(eb, px + 9 + eyeShift, py + 10, 2, 2);
                g.FillEllipse(eb, px + t - 11 + eyeShift, py + 10, 2, 2);
            }
            // pluma do capacete
            Color plume = tier == 2 ? Color.FromArgb(255, 90, 40) : Color.FromArgb(238, 188, 28);
            using (var pp = new Pen(plume, 2))
            { g.DrawLine(pp, px + t / 2, py + 2, px + t / 2 - 3, py - 5); g.DrawLine(pp, px + t / 2, py + 2, px + t / 2, py - 7); g.DrawLine(pp, px + t / 2, py + 2, px + t / 2 + 3, py - 5); }

            // espada na mão direita (com brilho se elite)
            if (equipped.ContainsKey("MaoDireita"))
            {
                if (tier >= 1)
                {
                    Color glow = tier == 2 ? Color.FromArgb(120, 255, 220, 80) : Color.FromArgb(90, 120, 200, 255);
                    using (var gb = new SolidBrush(glow))
                        g.FillEllipse(gb, px + t - 8, py + 4, 10, t - 4);
                }
                g.DrawLine(new Pen(Color.FromArgb(220, 230, 240), 2), px + t - 2, py + 6, px + t - 2, py + t - 3);
                g.FillRectangle(new SolidBrush(Color.FromArgb(148, 98, 28)), px + t - 5, py + 13, 6, 3);
            }
            // escudo na mão esquerda
            if (equipped.ContainsKey("MaoEsquerda"))
            {
                var sp = new Point[] { new Point(px - 4, py + 9), new Point(px + 3, py + 11), new Point(px + 3, py + 18), new Point(px - 1, py + 21), new Point(px - 4, py + 18) };
                g.FillPolygon(new SolidBrush(Color.FromArgb(120, 110, 100)), sp);
                g.DrawPolygon(new Pen(Color.FromArgb(200, 200, 210), 1), sp);
            }
        }

        private void DrawPet(Graphics g, Pet pet, int px, int py)
        {
            int t = TILE_SZ - 6;
            if (pet.Type == "LOBO")
            {
                g.FillEllipse(new SolidBrush(Color.FromArgb(158, 145, 118)), px + 2, py + 6, t - 4, t - 8);
                g.FillEllipse(new SolidBrush(Color.FromArgb(178, 162, 132)), px + 4, py + 1, t - 8, t - 8);
                g.FillEllipse(new SolidBrush(Color.FromArgb(250, 192, 0)), px + 5, py + 5, 3, 3);
                g.FillEllipse(new SolidBrush(Color.FromArgb(250, 192, 0)), px + t - 8, py + 5, 3, 3);
                g.FillPolygon(new SolidBrush(Color.FromArgb(178, 162, 132)), new Point[] { new Point(px + 5, py + 4), new Point(px + 3, py), new Point(px + 9, py + 3) });
                g.FillPolygon(new SolidBrush(Color.FromArgb(178, 162, 132)), new Point[] { new Point(px + t - 6, py + 4), new Point(px + t - 4, py), new Point(px + t - 10, py + 3) });
                // Coleira azul para diferenciar de monstro
                g.DrawEllipse(new Pen(Color.CornflowerBlue, 2), px + 5, py + 8, t - 10, 5);
            }
            else // DRAGAO PET — roxo menor, sem HP bar
            {
                using (var br = new LinearGradientBrush(new Rectangle(px, py, t, t), Color.FromArgb(155, 45, 195), Color.FromArgb(75, 8, 115), LinearGradientMode.Vertical))
                    g.FillEllipse(br, px, py + 2, t, t - 4);
                g.FillEllipse(new SolidBrush(Color.FromArgb(218, 198, 0)), px + 4, py + 5, 3, 3);
                g.FillEllipse(new SolidBrush(Color.FromArgb(218, 198, 0)), px + t - 7, py + 5, 3, 3);
                g.FillPolygon(new SolidBrush(Color.FromArgb(118, 28, 158)), new Point[] { new Point(px, py + 4), new Point(px - 5, py), new Point(px + 4, py + 8) });
                g.FillPolygon(new SolidBrush(Color.FromArgb(118, 28, 158)), new Point[] { new Point(px + t, py + 4), new Point(px + t + 5, py), new Point(px + t - 4, py + 8) });
                // Coleira azul
                g.DrawEllipse(new Pen(Color.CornflowerBlue, 2), px + 3, py + 8, t - 6, 5);
            }
        }

        // ══════════════════════════════════════════════════════════════
        //  EQUIP GRID
        // ══════════════════════════════════════════════════════════════
        private void DrawEquipGrid(object sender, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            string[] slots = new string[] { "Capacete", "Colar", "", "MaoEsquerda", "Roupa", "MaoDireita", "Anel1", "Luva", "Anel2", "", "Bota", "" };
            string[] icons = new string[] { "🪖", "📿", "", "🛡", "🧥", "🗡", "💍", "🧤", "💍", "", "🥾", "" };
            string[] lbls = new string[] { "Capacete", "Colar", "", "Mão Esq.", "Roupa", "Mão Dir.", "Anel1", "Luvas", "Anel2", "", "Bota", "" };
            int sz = 70, gx = 8, gy = 6, cols = 3;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == "") continue;
                int col = i % cols, row = i / cols, bx = col * (sz + gx), by = row * (sz + gy + 14);
                var r = new Rectangle(bx, by, sz, sz);
                bool has = equipped.ContainsKey(slots[i]);
                GameItem gi2 = has ? equipped[slots[i]] : null;
                Color bc = !has ? Color.FromArgb(68, 58, 48) : gi2.Rarity == 3 ? Color.FromArgb(220, 50, 50) : gi2.Rarity == 2 ? Color.FromArgb(180, 60, 220) : gi2.Rarity == 1 ? Color.FromArgb(60, 120, 220) : Color.FromArgb(100, 160, 60);
                g.FillRectangle(new SolidBrush(has ? Color.FromArgb(38, 58, 33) : Color.FromArgb(28, 23, 18)), r);
                g.DrawRectangle(new Pen(bc, has ? 2f : 1f), r);
                if (has)
                {
                    DrawItemSprite(g, gi2.Slot, bx + 2, by + 2, sz - 4, RarColor(gi2.Rarity), gi2.Rarity);
                    string name = gi2.Name.Length > 11 ? gi2.Name.Substring(0, 10) + "…" : gi2.Name;
                    using (var f = new Font("Segoe UI", 7, FontStyle.Bold))
                        g.DrawString(name, f, new SolidBrush(Color.FromArgb(220, 210, 178)), bx + 2, by + sz - 16);
                }
                else
                    using (var f = new Font("Segoe UI", 13))
                        g.DrawString(icons[i], f, new SolidBrush(Color.FromArgb(75, 68, 58)), bx + 4, by + 4);
                using (var f2 = new Font("Segoe UI", 7))
                    g.DrawString(lbls[i], f2, new SolidBrush(Color.FromArgb(85, 76, 62)), bx, by + sz + 2);
            }
        }

        private void EquipGridClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            string[] slots = new string[] { "Capacete", "Colar", "", "MaoEsquerda", "Roupa", "MaoDireita", "Anel1", "Luva", "Anel2", "", "Bota", "" };
            int sz = 70, gx = 8, gy = 6, cols = 3;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == "") continue;
                int col = i % cols, row = i / cols, bx = col * (sz + gx), by = row * (sz + gy + 14);
                if (e.X >= bx && e.X <= bx + sz && e.Y >= by && e.Y <= by + sz && equipped.ContainsKey(slots[i]))
                { clickedSlotKey = slots[i]; ctxEquip.Show(equipGrid, e.Location); return; }
            }
        }

        private void EquipRemove(object sender, EventArgs e)
        {
            if (clickedSlotKey == null || !equipped.ContainsKey(clickedSlotKey)) return;
            if (lstInv.Items.Count >= 12) { Log("🎒 Mochila cheia!"); return; }
            lstInv.Items.Add(equipped[clickedSlotKey]);
            equipped.Remove(clickedSlotKey);
            Log("↩  Item desequipado.");
            clickedSlotKey = null;
            ReturnFocusToForm();
            RefreshStatus();
        }

        // ══════════════════════════════════════════════════════════════
        //  NEARBY LIST
        // ══════════════════════════════════════════════════════════════
        private void NearbyDraw(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            e.DrawBackground();
            var m = lstNearby.Items[e.Index] as Monster;
            if (m == null) return;
            bool isTarget = m == targetMonster && attacking;
            Color tc = isTarget ? Color.FromArgb(255, 80, 80) : Color.FromArgb(80, 220, 80);
            int dist = Math.Abs(m.X - playerX) + Math.Abs(m.Y - playerY);
            string lbl = m.Type + " HP:" + m.Hp + "/" + m.MaxHp + " (" + dist + "t)";
            e.Graphics.DrawString(lbl, e.Font, new SolidBrush(tc), e.Bounds);
            e.DrawFocusRectangle();
        }

        private void NearbyClick(object sender, MouseEventArgs e)
        {
            int idx = lstNearby.IndexFromPoint(e.Location);
            if (idx == ListBox.NoMatches) return;
            var mob = lstNearby.Items[idx] as Monster;
            if (mob == null) return;

            if (mob == targetMonster && attacking)
            {
                attacking = false; movePath.Clear();
                Log("✋  Parou de atacar " + mob.Type + ". Monstro continua seguindo!");
            }
            else
            {
                targetMonster = mob; attacking = true;
                MoveToMob(mob);
                Log("⚔  Indo atacar " + mob.Type + "...");
            }
            ReturnFocusToForm();
            RefreshStatus();
        }

        // BFS para tile adjacente ao monstro
        private void MoveToMob(Monster mob)
        {
            int[] dxa = new int[] { 0, 0, -1, 1 }, dya = new int[] { -1, 1, 0, 0 };
            Point best = new Point(-1, -1); int bestD = 9999;
            for (int i = 0; i < 4; i++)
            {
                int nx = mob.X + dxa[i], ny = mob.Y + dya[i];
                if (nx < 0 || nx >= WORLD_W || ny < 0 || ny >= WORLD_H || map[ny, nx] == '#') continue;
                int d = Math.Abs(nx - playerX) + Math.Abs(ny - playerY);
                if (d < bestD) { bestD = d; best = new Point(nx, ny); }
            }
            if (best.X >= 0) movePath = BFS(playerX, playerY, best.X, best.Y);
        }

        // ══════════════════════════════════════════════════════════════
        //  STATUS
        // ══════════════════════════════════════════════════════════════
        private void RefreshStatus()
        {
            int bA = 0, bD = 0, bM = 0, bMp2 = 0;
            foreach (var it in equipped.Values) { bA += it.BonusAtk; bD += it.BonusDef; bM += it.BonusMAtk; bMp2 += it.BonusMp; }
            lblLvl.Text = "Lv " + playerLvl + "  ATK " + (playerBaseAtk + bA) + "  DEF " + (playerDef + bD) + "  MAtk " + bM;
            SetBar(hpFill, hpBar, playerHp, playerMaxHp); lblHp.Text = playerHp + "/" + playerMaxHp;
            SetBar(mpFill, mpBar, playerMp, playerMaxMp); lblMp.Text = playerMp + "/" + playerMaxMp;
            SetBar(expFill, expBar, playerExp, playerExpNeeded); lblExp.Text = playerExp + "/" + playerExpNeeded;
            lblGold.Text = "💰 " + playerGold + " gold";
            if (targetMonster != null && attacking)
            {
                lblMobName.Text = targetMonster.Type + " ◀ ATACANDO";
                SetBar(mobHpFill, mobHpBar, targetMonster.Hp, targetMonster.MaxHp);
                lblMobHp.Text = "HP: " + targetMonster.Hp + "/" + targetMonster.MaxHp;
            }
            else if (targetMonster != null)
            {
                lblMobName.Text = targetMonster.Type;
                SetBar(mobHpFill, mobHpBar, targetMonster.Hp, targetMonster.MaxHp);
                lblMobHp.Text = "HP: " + targetMonster.Hp + "/" + targetMonster.MaxHp;
            }
            else { lblMobName.Text = "— nenhum —"; SetBar(mobHpFill, mobHpBar, 0, 1); lblMobHp.Text = ""; }
            string pt = "";
            if (hasLobo) pt += "🐺 Lobo" + (activePet != null && activePet.Type == "LOBO" ? " [ATIVO]" : "") + "\n";
            if (hasDragao) pt += "🐉 Dragão" + (activePet != null && activePet.Type == "DRAGAO" ? " [ATIVO]" : "") + "\n";
            lblPet.Text = pt == "" ? "Nenhum pet." : pt.TrimEnd();
            btnPetLobo.Visible = hasLobo;
            btnPetDragao.Visible = hasDragao;
            equipGrid.Invalidate();
            lstInv.Invalidate();
            lstNearby.Invalidate();
        }

        private void SetBar(Panel fill, Panel bg, int v, int mx)
        { if (mx <= 0) mx = 1; fill.Width = Math.Max(1, (int)(bg.Width * Math.Max(0f, Math.Min(1f, (float)v / mx)))); }

        // ══════════════════════════════════════════════════════════════
        //  TIMERS
        // ══════════════════════════════════════════════════════════════
        private void AnimTick(object sender, EventArgs e)
        {
            tick++;
            foreach (var m in monsters)
            {
                m.OffY2 = (float)(Math.Sin(tick * 0.12 + m.X * 0.5) * 1.2);
                if (!m.Spawned) { m.RenderX = m.X; m.RenderY = m.Y; m.Spawned = true; }
                float ddx = m.X - m.RenderX, ddy = m.Y - m.RenderY;
                bool mv = Math.Abs(ddx) > 0.02f || Math.Abs(ddy) > 0.02f;
                if (mv)
                {
                    m.RenderX += ddx * 0.3f;
                    m.RenderY += ddy * 0.3f;
                    m.WalkPhase += 0.6f;
                }
                if (m.HitFlash > 0) m.HitFlash--;
                m.LungeX *= 0.6f; m.LungeY *= 0.6f;
            }

            // jogador: interpolação suave + passada
            {
                float ddx = playerX - playerRenderX, ddy = playerY - playerRenderY;
                if (Math.Abs(ddx) > 0.02f || Math.Abs(ddy) > 0.02f)
                {
                    playerRenderX += ddx * 0.35f;
                    playerRenderY += ddy * 0.35f;
                    playerWalkPhase += 0.7f;
                }
                if (playerHitFlash > 0) playerHitFlash--;
                playerLungeX *= 0.6f; playerLungeY *= 0.6f;
            }

            // decai screen shake
            shakeX *= 0.75f; shakeY *= 0.75f;
            if (Math.Abs(shakeX) < 0.3f) shakeX = 0;
            if (Math.Abs(shakeY) < 0.3f) shakeY = 0;

            // faíscas de aura quando equipamento de elite
            int eaura = EliteTier();
            if (eaura > 0 && tick % 6 == 0)
            {
                Color sc = eaura == 2 ? Color.FromArgb(255, 215, 80) : Color.FromArgb(120, 200, 255);
                float wx2 = playerRenderX * TILE_SZ + TILE_SZ / 2 + (float)((rnd.NextDouble() - 0.5) * TILE_SZ);
                float wy2 = playerRenderY * TILE_SZ + TILE_SZ;
                particles.Add(new Particle { X = wx2, Y = wy2, VX = 0, VY = -0.6f, Life = 1f, MaxLife = 1f, Size = 3, Color = sc, Gravity = false, Kind = 2 });
            }

            // atualiza partículas
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                p.X += p.VX; p.Y += p.VY;
                if (p.Gravity) p.VY += 0.25f;
                p.VX *= 0.96f;
                p.Life -= 1f / 28f;
                if (p.Life <= 0) particles.RemoveAt(i);
            }

            // atualiza projéteis
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                shots[i].Prog += 0.22f;
                if (shots[i].Prog >= 1f) shots.RemoveAt(i);
            }

            // Pet se move suavemente
            if (activePet != null)
            {
                float targetPX, targetPY;
                if (attacking && targetMonster != null)
                {
                    // Vai até o monstro
                    targetPX = targetMonster.X * TILE_SZ + 4;
                    targetPY = targetMonster.Y * TILE_SZ + 4;
                }
                else
                {
                    // Anda aleatório perto do jogador
                    float jX = (float)(Math.Sin(tick * 0.07) * 18);
                    float jY = (float)(Math.Cos(tick * 0.05) * 10);
                    targetPX = playerX * TILE_SZ + jX - TILE_SZ;
                    targetPY = playerY * TILE_SZ + jY;
                }
                activePet.PX += (targetPX - activePet.PX) * 0.06f;
                activePet.PY += (targetPY - activePet.PY) * 0.06f;
            }

            // Pathfinding step
            if (movePath.Count > 0 && (DateTime.Now - lastMoveTime).TotalMilliseconds >= MOVE_MS)
            {
                var next = movePath.Peek();
                // Se bloqueado por monstro ou parede, recalcula
                if (map[next.Y, next.X] == '#' || GetMob(next.X, next.Y) != null)
                {
                    movePath.Clear();
                    if (attacking && targetMonster != null) MoveToMob(targetMonster);
                }
                else
                {
                    movePath.Dequeue();
                    if (next.X < playerX) playerFacing = 2;
                    else if (next.X > playerX) playerFacing = 3;
                    else if (next.Y < playerY) playerFacing = 1;
                    else if (next.Y > playerY) playerFacing = 0;
                    playerX = next.X; playerY = next.Y;
                    lastMoveTime = DateTime.Now;
                    UpdateCam(); ChecarChao(); RefreshStatus();
                }
            }

            // Persegue/posiciona conforme o alcance da arma
            if (attacking && targetMonster != null)
            {
                int dist = Math.Abs(playerX - targetMonster.X) + Math.Abs(playerY - targetMonster.Y);
                if (dist <= AttackRange()) movePath.Clear();          // dentro do alcance → para e ataca
                else if (movePath.Count == 0) MoveToMob(targetMonster); // fora → aproxima
            }

            for (int i = floats.Count - 1; i >= 0; i--)
            { floats[i].Y -= floats[i].VY; floats[i].Alpha -= 0.025f; if (floats[i].Alpha <= 0) floats.RemoveAt(i); }

            canvas.Invalidate();
        }

        private void GameTick(object sender, EventArgs e)
        {
            // Combate automático: corpo-a-corpo (adjacente) ou à distância (arco)
            if (attacking && targetMonster != null)
            {
                int dist = Math.Abs(playerX - targetMonster.X) + Math.Abs(playerY - targetMonster.Y);
                if (dist <= AttackRange() && (DateTime.Now - lastCombatTime).TotalMilliseconds >= COMBAT_MS)
                    DoCombat();
            }

            // Monstros se movem SEMPRE — BFS para perseguição, random para movimento
            var copy = new List<Monster>(monsters);
            foreach (var m in copy)
            {
                m.MoveTimer++;
                if (m.MoveTimer < 2) continue;
                m.MoveTimer = 0;

                int dx = playerX - m.X, dy = playerY - m.Y;
                int dist2 = Math.Abs(dx) + Math.Abs(dy);
                // monstro provocado persegue de bem mais longe (você o atingiu)
                bool aggro = (m.Aggressive || m.Provoked) && dist2 <= (m.Provoked ? 40 : 8);

                int nx = m.X, ny = m.Y;

                if (aggro && dist2 > 1)
                {
                    // BFS de um passo para desviar de obstáculos
                    nx = m.X; ny = m.Y;
                    var step = BFSOneStep(m.X, m.Y, playerX, playerY);
                    if (step.X >= 0) { nx = step.X; ny = step.Y; }
                }
                else
                {
                    // Movimento aleatório garantido
                    int dir = rnd.Next(4);
                    if (dir == 0) ny--;
                    else if (dir == 1) ny++;
                    else if (dir == 2) nx--;
                    else nx++;
                }

                if (nx > 0 && nx < WORLD_W - 1 && ny > 0 && ny < WORLD_H - 1 &&
                    map[ny, nx] == '.' &&
                    !(playerX == nx && playerY == ny) &&
                    GetMob(nx, ny) == null)
                {
                    if (nx < m.X) m.Facing = 2;
                    else if (nx > m.X) m.Facing = 3;
                    else if (ny < m.Y) m.Facing = 1; else if (ny > m.Y) m.Facing = 0;
                    m.X = nx; m.Y = ny;
                }

                // Monstro ataca jogador se adjacente — mesmo que player pare de atacar
                if ((m.Aggressive || m.Provoked) && Math.Abs(m.X - playerX) + Math.Abs(m.Y - playerY) == 1)
                {
                    if ((DateTime.Now - lastCombatTime).TotalMilliseconds >= COMBAT_MS)
                    {
                        int bD = 0; foreach (var it in equipped.Values) bD += it.BonusDef;
                        int dano = Math.Max(1, m.Atk - (playerDef + bD));
                        playerHp -= dano;
                        // efeitos: lunge do monstro, flash e shake no jogador
                        m.LungeX = Math.Sign(playerX - m.X) * 6f;
                        m.LungeY = Math.Sign(playerY - m.Y) * 6f;
                        playerHitFlash = 4;
                        Shake(4f);
                        float pcx = playerRenderX * TILE_SZ + TILE_SZ / 2, pcy = playerRenderY * TILE_SZ + TILE_SZ / 2;
                        SpawnSpray(pcx, pcy, Color.FromArgb(220, 60, 40), 8, playerX - m.X, playerY - m.Y, 3.2f, 4);
                        Log("💥  " + m.Type + " te causou " + dano + " de dano!");
                        AddFloat("-" + dano, (playerX - camX) * TILE_SZ, (playerY - camY) * TILE_SZ - 20, Color.FromArgb(255, 200, 50));
                        lastCombatTime = DateTime.Now;
                        if (!attacking) targetMonster = m; // mostra no painel
                        if (playerHp <= 0) { MessageBox.Show("Você foi derrotado!", "Fim de Jogo"); ResetGame(); return; }
                        RefreshStatus();
                    }
                }
            }

            // ── Regeneração lenta de HP/MP ──
            bool emCombate = (DateTime.Now - lastCombatTime).TotalMilliseconds < 3000;
            if (playerHp > 0)
            {
                int hpRegen = emCombate ? 1 : 3 + playerLvl / 5;
                int mpRegen = emCombate ? 2 : 4 + playerLvl / 4;
                if (playerHp < playerMaxHp) playerHp = Math.Min(playerMaxHp, playerHp + hpRegen);
                if (playerMp < playerMaxMp) playerMp = Math.Min(playerMaxMp, playerMp + mpRegen);
                RefreshStatus();
            }

            UpdateNearby();
        }

        // BFS dá apenas 1 passo na direção do destino, desviando paredes
        private Point BFSOneStep(int sx2, int sy2, int tx2, int ty2)
        {
            if (sx2 == tx2 && sy2 == ty2) return new Point(-1, -1);
            var prev = new Dictionary<int, int>();
            var q = new Queue<int>();
            int start = sy2 * WORLD_W + sx2, goal = ty2 * WORLD_W + tx2;
            q.Enqueue(start); prev[start] = -1;
            int[] dxa = new int[] { 0, 0, -1, 1 }, dya = new int[] { -1, 1, 0, 0 };
            bool found = false;
            while (q.Count > 0 && !found)
            {
                int cur = q.Dequeue();
                if (cur == goal) { found = true; break; }
                int cx2 = cur % WORLD_W, cy2 = cur / WORLD_W;
                for (int d = 0; d < 4; d++)
                {
                    int nx2 = cx2 + dxa[d], ny2 = cy2 + dya[d];
                    if (nx2 < 0 || nx2 >= WORLD_W || ny2 < 0 || ny2 >= WORLD_H) continue;
                    if (map[ny2, nx2] == '#') continue;
                    // Permite passar por tiles com monstros (não bloqueia)
                    int ni = ny2 * WORLD_W + nx2;
                    if (!prev.ContainsKey(ni)) { prev[ni] = cur; q.Enqueue(ni); }
                }
            }
            if (!found) return new Point(-1, -1);
            // Volta pelo caminho e pega o primeiro passo
            int c3 = goal;
            while (prev.ContainsKey(c3) && prev[c3] != start && prev[c3] != -1) c3 = prev[c3];
            if (c3 == goal && prev[c3] == start) { } // passo único
            return new Point(c3 % WORLD_W, c3 / WORLD_W);
        }

        private void PoisonTick(object sender, EventArgs e)
        {
            for (int i = poisonEffects.Count - 1; i >= 0; i--)
            {
                var pe = poisonEffects[i];
                if (pe.Target == null || pe.Target.Hp <= 0 || !monsters.Contains(pe.Target))
                { poisonEffects.RemoveAt(i); continue; }
                int dmg = pe.DmgPerTick > 0 ? pe.DmgPerTick : 5;
                pe.Target.Hp -= dmg;
                Log("☠  Veneno causou " + dmg + " de dano em " + pe.Target.Type + "!");
                AddFloat("-" + dmg + "☠", (pe.Target.X - camX) * TILE_SZ, (pe.Target.Y - camY) * TILE_SZ - 20, Color.FromArgb(80, 220, 40));
                pe.TicksLeft--;
                if (pe.TicksLeft <= 0 || pe.Target.Hp <= 0)
                {
                    pe.Target.Poisoned = false;
                    if (pe.Target.Hp <= 0) KillMob(pe.Target);
                    poisonEffects.RemoveAt(i);
                }
            }
            RefreshStatus();
        }

        // ══════════════════════════════════════════════════════════════
        //  INPUT — SETAS SÓ MOVEM O JOGADOR
        // ══════════════════════════════════════════════════════════════
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Intercepta setas ANTES que qualquer controle filho as processe
            if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Left || keyData == Keys.Right)
            {
                HandleMovement(keyData);
                return true; // consome o evento — não passa para ListBox/Button
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                attacking = false; movePath.Clear();
                e.Handled = true;
            }
        }

        private void HandleMovement(Keys key)
        {
            if ((DateTime.Now - lastMoveTime).TotalMilliseconds < MOVE_MS) return;
            movePath.Clear(); // Cancela pathfinding ao mover manualmente

            int nx = playerX, ny = playerY;
            if (key == Keys.Up) { ny--; playerFacing = 1; }
            else if (key == Keys.Down) { ny++; playerFacing = 0; }
            else if (key == Keys.Left) { nx--; playerFacing = 2; }
            else if (key == Keys.Right) { nx++; playerFacing = 3; }

            if (nx < 0 || nx >= WORLD_W || ny < 0 || ny >= WORLD_H) return;
            if (map[ny, nx] == '#') return;

            var mob = GetMob(nx, ny);
            if (mob != null)
            {
                targetMonster = mob; attacking = true;
                if ((DateTime.Now - lastCombatTime).TotalMilliseconds >= COMBAT_MS) DoCombat();
            }
            else
            {
                playerX = nx; playerY = ny; lastMoveTime = DateTime.Now;
                if (!attacking) targetMonster = null;
                UpdateCam(); ChecarChao();
            }
            RefreshStatus();
        }
        // ══════════════════════════════════════════════════════════════
        //  CANVAS CLICK
        // ══════════════════════════════════════════════════════════════
        private void CanvasClick(object sender, MouseEventArgs e)
        {
            int col = e.X / TILE_SZ, row = e.Y / TILE_SZ;
            int wx = camX + col, wy = camY + row;
            if (wx < 0 || wx >= WORLD_W || wy < 0 || wy >= WORLD_H) return;
            var mob = GetMob(wx, wy);
            if (mob != null)
            {
                if (mob == targetMonster && attacking) { attacking = false; movePath.Clear(); Log("✋  Parou de atacar."); }
                else { targetMonster = mob; attacking = true; MoveToMob(mob); Log("⚔  Indo atacar " + mob.Type + "..."); }
                RefreshStatus(); return;
            }
            if (e.Button == MouseButtons.Left) movePath = BFS(playerX, playerY, wx, wy);
        }

        // ══════════════════════════════════════════════════════════════
        //  MAGIAS
        // ══════════════════════════════════════════════════════════════
        private const int SPELL_COST = 12;
        private void CastSpell(string tipo)
        {
            if (targetMonster == null) { Log("⚠  Selecione um alvo primeiro!"); return; }
            if (playerMp < SPELL_COST) { Log("⚠  Mana insuficiente!"); return; }
            int dist = Math.Abs(playerX - targetMonster.X) + Math.Abs(playerY - targetMonster.Y);
            if (dist > 7) { Log("⚠  Muito distante (máx 7)!"); return; }
            if ((DateTime.Now - lastCombatTime).TotalMilliseconds < COMBAT_MS) { Log("⚠  Aguarde o cooldown!"); return; }
            playerMp -= SPELL_COST; lastCombatTime = DateTime.Now;
            targetMonster.Provoked = true;
            animType = tipo; animMX = targetMonster.X; animMY = targetMonster.Y;
            spellTimer.Start();
            float mcx = targetMonster.RenderX * TILE_SZ + TILE_SZ / 2, mcy = targetMonster.RenderY * TILE_SZ + TILE_SZ / 2;
            float pcx = playerRenderX * TILE_SZ + TILE_SZ / 2, pcy = playerRenderY * TILE_SZ + TILE_SZ / 2;
            targetMonster.HitFlash = 4;

            // dano escala com LEVEL e ATAQUE MÁGICO (MAtk dos itens)
            int matk = TotalMAtk();
            int dmgFogo  = 18 + playerLvl * 2 + matk * 2;
            int dmgGelo  = 18 + playerLvl * 2 + matk * 2;
            int dmgVen   = 25 + playerLvl + matk;             // dano imediato
            int venTick  = 6 + playerLvl / 3 + matk / 3;      // dano por segundo (5s)

            switch (tipo)
            {
                case "FOGO":
                    SpawnShot(pcx, pcy, mcx, mcy, Color.FromArgb(255, 130, 20), 1);
                    targetMonster.Hp -= dmgFogo; Beep(880, 80); Shake(3f);
                    SpawnParticles(mcx, mcy, Color.FromArgb(255, 160, 30), 16, 4f, 5, true, 0);
                    SpawnParticles(mcx, mcy, Color.FromArgb(255, 90, 10), 10, 2.5f, 6, true, 0);
                    SpawnParticles(mcx, mcy, Color.FromArgb(80, 70, 60), 6, 1.5f, 7, true, 0);
                    AddFloat("🔥-" + dmgFogo, (targetMonster.X - camX) * TILE_SZ, (targetMonster.Y - camY) * TILE_SZ - 24, Color.FromArgb(255, 140, 20));
                    Log("🔥  Fogo causou " + dmgFogo + " de dano em " + targetMonster.Type + "!"); break;
                case "GELO":
                    SpawnShot(pcx, pcy, mcx, mcy, Color.FromArgb(80, 200, 255), 1);
                    targetMonster.Hp -= dmgGelo; Beep(440, 80); Shake(2f);
                    SpawnParticles(mcx, mcy, Color.FromArgb(150, 230, 255), 14, 4.5f, 4, true, 1);
                    SpawnParticles(mcx, mcy, Color.FromArgb(220, 245, 255), 8, 2f, 5, false, 2);
                    AddFloat("❄-" + dmgGelo, (targetMonster.X - camX) * TILE_SZ, (targetMonster.Y - camY) * TILE_SZ - 24, Color.FromArgb(80, 200, 255));
                    Log("❄  Gelo causou " + dmgGelo + " de dano em " + targetMonster.Type + "!"); break;
                case "VENENO":
                    SpawnShot(pcx, pcy, mcx, mcy, Color.FromArgb(110, 220, 40), 1);
                    targetMonster.Hp -= dmgVen; targetMonster.Poisoned = true;
                    poisonEffects.RemoveAll(p => p.Target == targetMonster);
                    poisonEffects.Add(new PoisonEffect { Target = targetMonster, TicksLeft = 5, DmgPerTick = venTick });
                    Beep(330, 100);
                    SpawnParticles(mcx, mcy, Color.FromArgb(120, 220, 40), 14, 2.2f, 6, false, 0);
                    SpawnParticles(mcx, mcy, Color.FromArgb(60, 160, 20), 8, 1.2f, 7, false, 0);
                    AddFloat("☠-" + dmgVen, (targetMonster.X - camX) * TILE_SZ, (targetMonster.Y - camY) * TILE_SZ - 24, Color.FromArgb(80, 220, 40));
                    Log("☠  Veneno: " + dmgVen + " dmg + " + venTick + "/s por 5s em " + targetMonster.Type + "!"); break;
            }
            if (targetMonster.Hp <= 0) { KillMob(targetMonster); targetMonster = null; attacking = false; }
            RefreshStatus();
        }

        // ══════════════════════════════════════════════════════════════
        //  COMBATE
        // ══════════════════════════════════════════════════════════════
        private void DoCombat()
        {
            if (targetMonster == null || targetMonster.Hp <= 0 || playerHp <= 0) return;
            lastCombatTime = DateTime.Now;
            string nome = targetMonster.Type;
            targetMonster.Provoked = true; // qualquer monstro atingido te persegue
            int dist = Math.Abs(playerX - targetMonster.X) + Math.Abs(playerY - targetMonster.Y);
            bool ranged = IsBowEquipped() && dist > 1;

            int totalAtk = TotalAtk();
            bool crit = rnd.Next(100) < 15;
            if (crit) totalAtk = (int)(totalAtk * 1.8f);
            targetMonster.Hp -= totalAtk;
            Beep(crit ? 990 : 660, 60);

            int eliteT = EliteTier();
            playerFacing = targetMonster.X < playerX ? 2 : targetMonster.X > playerX ? 3 : targetMonster.Y < playerY ? 1 : 0;
            float mcx = targetMonster.RenderX * TILE_SZ + TILE_SZ / 2, mcy = targetMonster.RenderY * TILE_SZ + TILE_SZ / 2;
            float pcx = playerRenderX * TILE_SZ + TILE_SZ / 2, pcy = playerRenderY * TILE_SZ + TILE_SZ / 2;

            if (ranged)
            {
                // flecha voando do herói até o monstro
                SpawnShot(pcx, pcy, mcx, mcy, Color.FromArgb(230, 220, 170), 0);
                Beep(720, 40);
            }
            else
            {
                playerLungeX = Math.Sign(targetMonster.X - playerX) * 8f;
                playerLungeY = Math.Sign(targetMonster.Y - playerY) * 8f;
            }
            targetMonster.HitFlash = 4;
            Shake(crit ? 7f : 3.5f);
            Color sparkC = eliteT == 2 ? Color.FromArgb(255, 230, 120) : eliteT == 1 ? Color.FromArgb(160, 220, 255) : Color.FromArgb(255, 240, 180);
            SpawnSpray(mcx, mcy, Color.FromArgb(220, 70, 50), crit ? 14 : 8, targetMonster.X - playerX, targetMonster.Y - playerY, 4f, 4);
            SpawnParticles(mcx, mcy, sparkC, crit ? 12 : 6, 3.5f, 3, false, 1);
            if (crit)
            {
                AddFloat("CRÍTICO! -" + totalAtk, (targetMonster.X - camX) * TILE_SZ - 10, (targetMonster.Y - camY) * TILE_SZ - 28, Color.FromArgb(255, 230, 60));
                SpawnParticles(mcx, mcy, Color.FromArgb(255, 215, 60), 10, 4.5f, 4, false, 2);
            }
            else
                AddFloat("-" + totalAtk, (targetMonster.X - camX) * TILE_SZ, (targetMonster.Y - camY) * TILE_SZ - 20, Color.FromArgb(255, 80, 50));
            Log((ranged ? "🏹 " : crit ? "⚔💥 CRÍTICO! " : "⚔  ") + "Você causou " + totalAtk + " de dano em " + nome + "!");
            if (activePet != null && targetMonster != null)
            {
                int petDmg = activePet.Atk;
                targetMonster.Hp -= petDmg;
                targetMonster.HitFlash = 4;
                Color pc = activePet.Type == "LOBO" ? Color.FromArgb(220, 200, 150) : Color.FromArgb(190, 90, 240);
                SpawnParticles(mcx, mcy, pc, 6, 3f, 3, false, 1);
                AddFloat("🐾-" + petDmg, (targetMonster.X - camX) * TILE_SZ + 12, (targetMonster.Y - camY) * TILE_SZ - 36, Color.FromArgb(220, 180, 80));
                Log((activePet.Type == "LOBO" ? "🐺" : "🐉") + "  Pet causou " + petDmg + " de dano em " + nome + "!");
            }
            if (targetMonster.Hp <= 0)
            { Log("✓  " + nome + " derrotado!"); KillMob(targetMonster); targetMonster = null; attacking = false; RefreshStatus(); return; }

            // contra-ataque só no corpo a corpo (à distância o monstro precisa te alcançar)
            if (!ranged)
            {
                int dano = Math.Max(1, targetMonster.Atk - TotalDef());
                playerHp -= dano;
                playerHitFlash = 3;
                SpawnSpray(pcx, pcy, Color.FromArgb(210, 60, 40), 6, playerX - targetMonster.X, playerY - targetMonster.Y, 2.8f, 3);
                AddFloat("-" + dano, (playerX - camX) * TILE_SZ, (playerY - camY) * TILE_SZ - 20, Color.FromArgb(255, 200, 50));
                Log("💥  " + nome + " revidou " + dano + " de dano!");
                if (playerHp <= 0) { MessageBox.Show("Você foi derrotado!", "Fim de Jogo"); ResetGame(); return; }
            }
            RefreshStatus();
        }

        private void KillMob(Monster m)
        {
            // explosão de morte
            float mcx = m.RenderX * TILE_SZ + TILE_SZ / 2, mcy = m.RenderY * TILE_SZ + TILE_SZ / 2;
            SpawnParticles(mcx, mcy, Color.FromArgb(220, 80, 50), 18, 4.5f, 5, true, 0);
            SpawnParticles(mcx, mcy, Color.FromArgb(60, 50, 40), 10, 2.5f, 6, true, 0);
            Shake(5f);
            poisonEffects.RemoveAll(p => p.Target == m);
            monsters.Remove(m);
            GanharExp(m.ExpReward);
            int g2 = m.Gold + rnd.Next(Math.Max(1, m.Gold / 2));
            playerGold += g2; Log("💰  +" + g2 + " gold!");
            GerarDrops(m);
            foreach (var d in mdefs) if (d.Type == m.Type) { SpawnMob(d); break; }
        }

        // ══════════════════════════════════════════════════════════════
        //  BFS COMPLETO
        // ══════════════════════════════════════════════════════════════
        private Queue<Point> BFS(int sx2, int sy2, int tx2, int ty2)
        {
            if (tx2 < 0 || tx2 >= WORLD_W || ty2 < 0 || ty2 >= WORLD_H || map[ty2, tx2] == '#') return new Queue<Point>();
            var prev = new Dictionary<int, int>();
            var q = new Queue<int>();
            int start = sy2 * WORLD_W + sx2, goal = ty2 * WORLD_W + tx2;
            q.Enqueue(start); prev[start] = -1;
            int[] dxa = new int[] { 0, 0, -1, 1 }, dya = new int[] { -1, 1, 0, 0 };
            while (q.Count > 0)
            {
                int cur = q.Dequeue(); if (cur == goal) break;
                int cx2 = cur % WORLD_W, cy2 = cur / WORLD_W;
                for (int d2 = 0; d2 < 4; d2++)
                {
                    int nx2 = cx2 + dxa[d2], ny2 = cy2 + dya[d2];
                    if (nx2 < 0 || nx2 >= WORLD_W || ny2 < 0 || ny2 >= WORLD_H || map[ny2, nx2] == '#') continue;
                    int ni = ny2 * WORLD_W + nx2;
                    if (!prev.ContainsKey(ni)) { prev[ni] = cur; q.Enqueue(ni); }
                }
            }
            if (!prev.ContainsKey(goal)) return new Queue<Point>();
            var path = new List<Point>(); int c3 = goal;
            while (c3 != start) { path.Add(new Point(c3 % WORLD_W, c3 / WORLD_W)); c3 = prev[c3]; }
            path.Reverse(); return new Queue<Point>(path);
        }

        // ══════════════════════════════════════════════════════════════
        //  DROPS
        // ══════════════════════════════════════════════════════════════
        private void GerarDrops(Monster m)
        {
            if (m.Type == "Lobo" && rnd.Next(100) < 50 && !hasLobo)
            { ground.Add(new GroundItem { X = m.X, Y = m.Y, PetType = "LOBO", ItemName = "Lobo Selvagem", Slot = "PET" }); Log("🐺 Drop: filhote de Lobo!"); return; }
            if (m.Type == "Dragao" && rnd.Next(100) < 15 && !hasDragao)
            { ground.Add(new GroundItem { X = m.X, Y = m.Y, PetType = "DRAGAO", ItemName = "Filhote de Dragão", Slot = "PET" }); Log("🐉 Drop: filhote de Dragão!"); return; }
            if (rnd.Next(100) >= 58) return;
            int tier = m.MinLevel <= 4 ? 0 : m.MinLevel <= 9 ? 1 : m.MinLevel <= 16 ? 2 : m.MinLevel <= 24 ? 3 : m.MinLevel <= 49 ? 4 : 5;
            string[][] nomes = new string[][]{
                new string[]{"Espada Enferrujada","Escudo de Madeira","Capacete Furado","Roupa de Couro","Luvas de Trapo","Botas Velhas","Anel Simples","Colar de Ossos","Arco de Caça"},
                new string[]{"Espada de Aço","Escudo de Ferro","Capacete de Ferro","Armadura de Couro","Luvas de Ferro","Botas de Ferro","Anel de Prata","Colar de Rubi","Arco de Aço"},
                new string[]{"Espada Encantada","Escudo de Aço","Elmo de Guerra","Cota de Malha","Manoplas de Aço","Grevas de Aço","Anel de Ouro","Colar de Safira","Arco Élfico"},
                new string[]{"Espada Rúnica","Escudo Abençoado","Elmo Rúnico","Armadura de Placas","Manoplas Rúnicas","Botas Rúnicas","Anel de Diamante","Colar de Esmeralda","Arco Rúnico"},
                new string[]{"Espada Lendária","Escudo Dragônico","Elmo Lendário","Armadura Lendária","Manoplas Lendárias","Botas Lendárias","Anel Lendário","Colar Lendário","Arco Dragônico"},
                new string[]{"Espada Infernal","Égide Demoníaca","Elmo do Abismo","Armadura Infernal","Manoplas Demoníacas","Botas do Abismo","Anel Flamejante","Colar Maldito","Arco Infernal"}
            };
            string[] slots = new string[] { "Espada", "Escudo", "Capacete", "Roupa", "Luva", "Bota", "Anel", "Colar", "Arco" };
            int[][] bvs = new int[][]{
                new int[]{5,3,2,4,1,2,5,6,6},
                new int[]{15,10,5,12,4,6,10,12,18},
                new int[]{28,18,10,22,8,12,18,20,34},
                new int[]{40,28,18,32,14,18,26,30,52},
                new int[]{60,45,28,50,22,26,40,45,78},
                new int[]{95,70,45,75,35,40,62,68,120}
            };
            int idx = rnd.Next(9);
            // raridade: tier5 = vermelho (3); demais escalam
            int rar;
            if (tier >= 5) rar = 3;
            else if (tier >= 4) rar = rnd.Next(100) < 35 ? 3 : 2;
            else if (tier >= 3) rar = rnd.Next(100) < 25 ? 2 : 1;
            else if (tier >= 2) rar = rnd.Next(100) < 30 ? 1 : 0;
            else rar = 0;
            int bv = bvs[tier][idx];
            var gi = new GroundItem { X = m.X, Y = m.Y, ItemName = nomes[tier][idx], Slot = slots[idx], Rarity = rar };
            if (slots[idx] == "Espada" || slots[idx] == "Arco") gi.BonusAtk = bv;
            else if (slots[idx] == "Colar") { gi.BonusAtk = bv / 2; gi.BonusMAtk = bv; }
            else if (slots[idx] == "Anel") { gi.BonusMAtk = bv; gi.BonusMp = bv * 2; }
            else gi.BonusDef = bv;
            ground.Add(gi);
            string tag = rar == 3 ? " [VERMELHO]" : rar == 2 ? " [ÉPICO]" : rar == 1 ? " [RARO]" : "";
            Log("💰  Drop: " + gi.ItemName + tag + "!");
        }

        private void ChecarChao()
        {
            var item = ground.Find(i => i.X == playerX && i.Y == playerY);
            if (item == null) return;
            if (item.GoldAmt > 0) { playerGold += item.GoldAmt; Log("💰  Coletou " + item.GoldAmt + " gold!"); ground.Remove(item); return; }
            if (item.PetType != null)
            {
                if (item.PetType == "LOBO") { hasLobo = true; Log("🐺 Lobo adotado! Clique 'Ativar Lobo'."); }
                else { hasDragao = true; Log("🐉 Dragão adotado! Clique 'Ativar Dragão'."); }
                ground.Remove(item); RefreshStatus(); return;
            }
            if (lstInv.Items.Count >= 12) { Log("🎒 Mochila cheia!"); return; }
            var ni = new GameItem { Name = item.ItemName, Slot = item.Slot, Rarity = item.Rarity, BonusAtk = item.BonusAtk, BonusDef = item.BonusDef, BonusMAtk = item.BonusMAtk, BonusMp = item.BonusMp };
            lstInv.Items.Add(ni); ground.Remove(item);
            Log("🎒  Coletou: " + ni.Name + (item.Rarity == 2 ? " [ÉPICO]" : item.Rarity == 1 ? " [RARO]" : "") + "!");
        }

        // ══════════════════════════════════════════════════════════════
        //  PETS
        // ══════════════════════════════════════════════════════════════
        private void AtivarPet(string tipo)
        {
            if (tipo == "LOBO" && !hasLobo) { Log("⚠  Sem Lobo."); return; }
            if (tipo == "DRAGAO" && !hasDragao) { Log("⚠  Sem Dragão."); return; }
            if (activePet != null && activePet.Type == tipo) { activePet = null; Log("Pet desativado."); RefreshStatus(); return; }
            activePet = new Pet { Type = tipo, Atk = tipo == "LOBO" ? 12 : 20, PX = (playerX - 1) * TILE_SZ, PY = playerY * TILE_SZ };
            Log((tipo == "LOBO" ? "🐺" : "🐉") + " " + tipo + " ativado!");
            RefreshStatus();
        }

        // ══════════════════════════════════════════════════════════════
        //  INVENTÁRIO
        // ══════════════════════════════════════════════════════════════
        private void InvMouseDown(object s, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            { int idx = lstInv.IndexFromPoint(e.Location); if (idx != ListBox.NoMatches) { lstInv.SelectedIndex = idx; ctxInv.Show(lstInv, e.Location); } }
        }

        private void InvDrawItem(object s, DrawItemEventArgs e)
        {
            if (e.Index < 0) return; e.DrawBackground();
            var it = lstInv.Items[e.Index] as GameItem;
            Color tc = Color.FromArgb(155, 145, 115);
            if (it != null)
            {
                if (it.PetType != null) tc = Color.FromArgb(195, 145, 250);
                else if (it.Rarity == 2) tc = Color.FromArgb(195, 95, 250);
                else if (it.Rarity == 1) tc = Color.FromArgb(95, 155, 250);
                else
                {
                    int vm = it.BonusAtk + it.BonusDef + it.BonusMAtk + it.BonusMp;
                    string ck = it.Slot;
                    if (it.Slot == "Espada" || it.Slot == "Escudo") ck = "MaoDireita";
                    if (it.Slot == "Anel") ck = "Anel1";
                    int ve = 0; if (equipped.ContainsKey(ck)) { var eq = equipped[ck]; ve = eq.BonusAtk + eq.BonusDef + eq.BonusMAtk + eq.BonusMp; }
                    tc = vm > ve ? Color.FromArgb(75, 215, 75) : vm < ve ? Color.FromArgb(215, 75, 75) : Color.FromArgb(155, 145, 115);
                }
            }
            // fundo da linha tingido por raridade
            if (it != null && (e.State & DrawItemState.Selected) == 0)
            {
                Color bg = it.PetType != null ? Color.FromArgb(40, 30, 55)
                    : it.Rarity == 2 ? Color.FromArgb(45, 25, 55)
                    : it.Rarity == 1 ? Color.FromArgb(22, 32, 55)
                    : Color.FromArgb(24, 20, 16);
                using (var bgb = new LinearGradientBrush(e.Bounds, bg, Color.FromArgb(14, 11, 9), LinearGradientMode.Horizontal))
                    e.Graphics.FillRectangle(bgb, e.Bounds);
                if (it.Rarity >= 1)
                {
                    Color edge = it.Rarity == 2 ? Color.FromArgb(180, 70, 220) : Color.FromArgb(60, 120, 220);
                    e.Graphics.FillRectangle(new SolidBrush(edge), e.Bounds.X, e.Bounds.Y, 2, e.Bounds.Height);
                }
            }
            if (it != null && it.PetType == null && it.Slot != "PET")
            {
                Color rc2 = it.Rarity == 2 ? Color.FromArgb(160, 50, 210) : it.Rarity == 1 ? Color.FromArgb(50, 110, 220) : Color.FromArgb(160, 120, 30);
                int isz = e.Bounds.Height - 4;
                DrawItemSprite(e.Graphics, it.Slot, e.Bounds.X + 3, e.Bounds.Y + 2, isz, rc2, it.Rarity);
            }
            using (var tf = new Font("Segoe UI", 9, FontStyle.Bold))
                e.Graphics.DrawString(it != null ? it.ToString() : "", tf, new SolidBrush(tc),
                    new Rectangle(e.Bounds.X + e.Bounds.Height + 4, e.Bounds.Y + (e.Bounds.Height - 16) / 2, e.Bounds.Width - e.Bounds.Height - 4, e.Bounds.Height));
            e.DrawFocusRectangle();
        }

        private void InvEquip(object s, EventArgs e)
        {
            if (!(lstInv.SelectedItem is GameItem item)) return;
            if (item.PetType != null) { AtivarPet(item.PetType); return; }
            string dest = item.Slot;
            if (item.Slot == "Espada") dest = !equipped.ContainsKey("MaoDireita") ? "MaoDireita" : "MaoEsquerda";
            else if (item.Slot == "Escudo") dest = "MaoEsquerda";
            else if (item.Slot == "Anel") dest = !equipped.ContainsKey("Anel1") ? "Anel1" : "Anel2";
            if (equipped.ContainsKey(dest)) { lstInv.Items.Add(equipped[dest]); equipped.Remove(dest); }
            equipped[dest] = item; lstInv.Items.Remove(item);
            Beep(780, 60); Log("✨  Equipou: " + item.Name + "!"); ReturnFocusToForm(); RefreshStatus();
        }

        private void InvDelete(object s, EventArgs e)
        {
            if (lstInv.SelectedItem is GameItem item) { lstInv.Items.Remove(item); Log("🗑  Destruiu: " + item.Name); }
        }

        // ══════════════════════════════════════════════════════════════
        //  EXP / LEVEL / LOG / RESET / FLOAT
        // ══════════════════════════════════════════════════════════════
        private void GanharExp(int q)
        {
            playerExp += q; Log("✦  +" + q + " EXP");
            while (playerExp >= playerExpNeeded)
            {
                playerLvl++; playerExp -= playerExpNeeded;
                // curva exigente porém alcançável (chega ~Lv80 com grind)
                playerExpNeeded = (int)(60 * Math.Pow(playerLvl, 1.9));
                playerMaxHp += 22; playerHp = playerMaxHp; playerMaxMp += 16; playerMp = playerMaxMp;
                playerBaseAtk += 5; playerDef += 2;
                Beep(1046, 120); Beep(1318, 200);
                // explosão dourada de level up
                float pcx = playerRenderX * TILE_SZ + TILE_SZ / 2, pcy = playerRenderY * TILE_SZ + TILE_SZ / 2;
                SpawnParticles(pcx, pcy, Color.FromArgb(255, 220, 60), 26, 4.5f, 5, false, 2);
                SpawnParticles(pcx, pcy, Color.FromArgb(255, 255, 200), 14, 2.5f, 4, false, 0);
                Shake(4f);
                AddFloat("LEVEL UP!", (playerX - camX) * TILE_SZ - 8, (playerY - camY) * TILE_SZ - 30, Color.FromArgb(255, 230, 60));
                Log("★  LEVEL UP! Cavaleiro é agora Level " + playerLvl + "!");
            }
        }

        private void AddFloat(string txt, float x, float y, Color c)
            => floats.Add(new FT { Text = txt, X = x, Y = y, Color = c, Alpha = 1f, VY = 0.8f });

        private void Log(string msg)
        {
            lstLog.Items.Add(msg);
            lstLog.TopIndex = lstLog.Items.Count - 1;
        }

        private void ResetGame()
        {
            playerX = 5; playerY = 5; playerHp = 100; playerMaxHp = 100; playerMp = 100; playerMaxMp = 100;
            playerBaseAtk = 15; playerDef = 5; playerLvl = 1; playerExp = 0; playerExpNeeded = 100; playerGold = 0;
            playerRenderX = 5; playerRenderY = 5; playerFacing = 0; playerWalkPhase = 0;
            playerHitFlash = 0; playerLungeX = 0; playerLungeY = 0; shakeX = 0; shakeY = 0;
            targetMonster = null; attacking = false; lastCombatTime = DateTime.MinValue;
            activePet = null; hasLobo = false; hasDragao = false;
            equipped.Clear(); lstInv.Items.Clear(); lstLog.Items.Clear(); floats.Clear(); movePath.Clear();
            poisonEffects.Clear(); particles.Clear();
            BuildWorld(); RefreshStatus();
        }
    }
}