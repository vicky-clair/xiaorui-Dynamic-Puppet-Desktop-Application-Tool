using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace FeitianDesktop
{
    public enum FairyPoseKind
    {
        Idle,
        WhipStrike,
        OopsSurprised,
        PickupReach
    }

    public struct SantaCargoVisual
    {
        public ImageTexture Texture;
        public Vector2 Pos;
        public Vector2 TrailStart;
        public float Scale;
        public float Rotation;
        public float Alpha;
        public bool IsFlying;
    }

    /// <summary>
    /// 电影级写实 2.5D 敦煌飞天 / 嫦娥玉兔 / 圣诞驯鹿礼车角色渲染器：
    /// - 支持透明高清姿态平滑淡入淡出、独立玉兔跳跃精灵、圣诞礼车货物图标与消失/显瑞光环特效；
    /// - 启动时仅同步解码 pose_idle.png，其余姿态后台并行解码；
    /// - 实时绘制半透明丝绸长飘带（预分配几何数组，零每帧堆分配）与星尘/雪花粒子。
    /// </summary>
    public partial class PhotorealFairy2D : Node2D
    {
        private struct Sparkle
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Life;
            public float MaxLife;
            public float Size;
            public Color Tint;
            public bool IsSnowflake;
        }

        private struct VanishIconFx
        {
            public ImageTexture Texture;
            public Vector2 Center;
            public float Age;
            public float Duration;
        }

        private struct AuspiciousRingFx
        {
            public Vector2 Center;
            public float Age;
            public float Duration;
        }

        private ImageTexture _texIdle;
        private ImageTexture _texWhip;
        private ImageTexture _texOops;
        private ImageTexture _texPickup;
        private ImageTexture _texRabbit;
        private int _skinLoadGeneration;
        private bool _isJadeRabbitSkin;
        private bool _isSantaSleighSkin;
        private bool _sleighSpriteVisible = true;
        private float _santaGiftGlow;
        private float _snowSpawnTimer;

        public Image IdleSourceImage { get; private set; }
        public bool IsJadeRabbitSkin => _isJadeRabbitSkin;
        public bool IsSantaSleighSkin => _isSantaSleighSkin;

        private Sprite2D _spriteA;
        private Sprite2D _spriteB;
        private Sprite2D _rabbitSprite;
        private bool _rabbitVisible;
        private Vector2 _rabbitScreenPos;
        private float _rabbitSparkleTimer;
        private FairyPoseKind _currentPose = FairyPoseKind.Idle;
        private float _crossfade = 1f;

        private readonly List<VanishIconFx> _vanishEffects = new();
        private readonly List<AuspiciousRingFx> _auspiciousEffects = new();
        private readonly List<SantaCargoVisual> _santaCargoVisuals = new();
        private Vector2 _lastKnownScreenSize = new(1920f, 1080f);

        private Vector2 _pos = new(1180f, 440f);
        private float _facingSign = 1f; // +1 = facing left (native art orientation), -1 = flipped facing right
        private float _hoverPhase;
        private float _displaySize = 460f; // Crisp cinematic presence on desktop (~33% of 1440p height)
        private string _sizePreset = "medium";
        private bool _particlesEnabled = true;

        // Long Silk Ribbon Whip state (Screenshot 1)
        private bool _whipActive;
        private Vector2 _whipTargetScreenPos;
        private float _whipExtension; // 0 = gentle idle drape, 1 = full horizontal whip lash to target icon!

        private Color _ribbonTopCol = new(0.88f, 0.56f, 0.38f, 0.80f);
        private Color _ribbonMidCol = new(0.42f, 0.68f, 0.64f, 0.78f);
        private Color _ribbonBotCol = new(0.90f, 0.60f, 0.40f, 0.76f);
        private Color _particleGlowCol = new(1.0f, 0.88f, 0.52f, 1.0f);

        private readonly List<Sparkle> _sparkles = new();
        private float _sparkleSpawnTimer;

        private bool _tetherActive;
        private Vector2 _tetherTargetPos;

        // Pre-allocated ribbon geometry buffers (zero per-frame heap allocations during 60 FPS whip!)
        private const int RibbonSegs = 32;
        private readonly Vector2[] _ribbonTopEdge = new Vector2[RibbonSegs + 1];
        private readonly Vector2[] _ribbonBotEdge = new Vector2[RibbonSegs + 1];
        private readonly Vector2[] _ribbonPolyPts = new Vector2[(RibbonSegs + 1) * 2];
        private readonly Color[] _ribbonPolyCols = new Color[(RibbonSegs + 1) * 2];

        public Vector2 ScreenPosition => _pos;
        public float DisplaySize => _displaySize;
        public float SafeHalfWidth => _displaySize * (_isSantaSleighSkin ? 0.48f : 0.54f) + 16f;
        public float SafeHalfHeight => _displaySize * (_isSantaSleighSkin ? 0.38f : 0.54f) + 18f;
        public bool IsLoaded => _texIdle != null;
        public bool HasActiveMagicVfx => _vanishEffects.Count > 0 || _auspiciousEffects.Count > 0 || _santaCargoVisuals.Count > 0;

        public override void _Ready()
        {
            _spriteA = new Sprite2D { Centered = true, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
            _spriteB = new Sprite2D { Centered = true, TextureFilter = TextureFilterEnum.LinearWithMipmaps, Modulate = new Color(1, 1, 1, 0) };
            _rabbitSprite = new Sprite2D
            {
                Name = "JadeRabbitSprite",
                Centered = true,
                TextureFilter = TextureFilterEnum.LinearWithMipmaps,
                Visible = false,
                ZIndex = 4
            };
            AddChild(_spriteA);
            AddChild(_spriteB);
            AddChild(_rabbitSprite);
        }

        public bool LoadSkin(SkinDefinition skin)
        {
            if (skin == null || !skin.IsPhotoreal2D || string.IsNullOrEmpty(skin.FolderPath))
                return false;

            int gen = ++_skinLoadGeneration;
            string folder = skin.FolderPath;
            _isJadeRabbitSkin = skin.IsJadeRabbitMode;
            _isSantaSleighSkin = skin.IsSantaSleighMode;
            _sleighSpriteVisible = !_isSantaSleighSkin;
            _santaGiftGlow = 0f;
            _vanishEffects.Clear();
            _auspiciousEffects.Clear();
            _santaCargoVisuals.Clear();

            // Load ONLY pose_idle.png synchronously so the fairy appears almost instantly (~50ms)!
            var idleImg = LoadPngImage(Path.Combine(folder, "pose_idle.png"));
            if (idleImg == null) return false;

            IdleSourceImage = idleImg;
            _texIdle = ImageTexture.CreateFromImage(idleImg);
            _texWhip = _texIdle;
            _texOops = _texIdle;
            _texPickup = _texIdle;
            _texRabbit = null;
            _rabbitVisible = false;
            if (_rabbitSprite != null)
            {
                _rabbitSprite.Visible = false;
                _rabbitSprite.Texture = null;
            }

            if (!string.IsNullOrWhiteSpace(skin.RibbonTopHex) && Color.HtmlIsValid(skin.RibbonTopHex)) { var c = new Color(skin.RibbonTopHex); c.A = 0.80f; _ribbonTopCol = c; }
            if (!string.IsNullOrWhiteSpace(skin.RibbonMidHex) && Color.HtmlIsValid(skin.RibbonMidHex)) { var c = new Color(skin.RibbonMidHex); c.A = 0.78f; _ribbonMidCol = c; }
            if (!string.IsNullOrWhiteSpace(skin.RibbonBotHex) && Color.HtmlIsValid(skin.RibbonBotHex)) { var c = new Color(skin.RibbonBotHex); c.A = 0.76f; _ribbonBotCol = c; }
            if (!string.IsNullOrWhiteSpace(skin.ParticleHex) && Color.HtmlIsValid(skin.ParticleHex)) _particleGlowCol = new Color(skin.ParticleHex);

            _currentPose = FairyPoseKind.Idle;
            _spriteA.Texture = _texIdle;
            _spriteA.Modulate = Colors.White;
            _spriteA.Visible = _sleighSpriteVisible;
            _spriteB.Texture = null;
            _spriteB.Modulate = new Color(1, 1, 1, 0);
            _spriteB.Visible = _sleighSpriteVisible;
            _crossfade = 1f;
            UpdateSpriteScale();

            // Decode the other 3 large 1024x1024 poses (and optional pet_rabbit.png) in parallel on background threads!
            System.Threading.Tasks.Task.Run(() =>
            {
                Image imgWhip = null, imgOops = null, imgPickup = null, imgRabbit = null;
                try
                {
                    System.Threading.Tasks.Parallel.Invoke(
                        () => imgWhip = LoadPngImage(Path.Combine(folder, "pose_whip.png")),
                        () => imgOops = LoadPngImage(Path.Combine(folder, "pose_oops.png")),
                        () => imgPickup = LoadPngImage(Path.Combine(folder, "pose_pickup.png")),
                        () => imgRabbit = LoadPngImage(Path.Combine(folder, "pet_rabbit.png"))
                    );
                }
                catch { }
                Callable.From(() =>
                {
                    if (gen != _skinLoadGeneration || !IsInstanceValid(this)) return;
                    if (imgWhip != null) _texWhip = ImageTexture.CreateFromImage(imgWhip);
                    if (imgOops != null) _texOops = ImageTexture.CreateFromImage(imgOops);
                    if (imgPickup != null) _texPickup = ImageTexture.CreateFromImage(imgPickup);
                    if (imgRabbit != null)
                    {
                        _texRabbit = ImageTexture.CreateFromImage(imgRabbit);
                        if (_rabbitSprite != null) _rabbitSprite.Texture = _texRabbit;
                    }
                    // Refresh live sprite if a non-idle pose was requested before async decode completed
                    if (_currentPose != FairyPoseKind.Idle && _spriteA != null)
                    {
                        _spriteA.Texture = _currentPose switch
                        {
                            FairyPoseKind.WhipStrike => _texWhip ?? _texIdle,
                            FairyPoseKind.OopsSurprised => _texOops ?? _texIdle,
                            FairyPoseKind.PickupReach => _texPickup ?? _texIdle,
                            _ => _texIdle
                        };
                        UpdateSpriteScale();
                    }
                }).CallDeferred();
            });
            return true;
        }

        private static Image LoadPngImage(string absPath)
        {
            if (!File.Exists(absPath)) return null;
            var img = new Image();
            return img.Load(absPath) == Error.Ok ? img : null;
        }

        public static float GetSizePresetMultiplier(string sizePreset) => sizePreset switch
        {
            "small" => 0.76f,
            "large" => 1.28f,
            _ => 1.00f
        };

        public static float ComputeDisplaySizeForScreen(Vector2 screenSize, string sizePreset = "medium", bool isWideSleigh = false)
        {
            // 启动早期 _monitorRect 尚未就绪时（0x0）安全回退到 1920x1080，绝不触发 Mathf.Clamp(min > max) 异常！
            float w = screenSize.X > 200f ? screenSize.X : 1920f;
            float h = screenSize.Y > 200f ? screenSize.Y : 1080f;

            // 同时按屏幕高度与宽度等比缩放，再叠加「小号/中号/大号」倍率，
            // 并严格按屏幕最大可用包络限幅，确保任意尺寸预设在 13~16 寸高 DPI 笔记本上也绝不超出屏幕边界！
            float byH = h * 0.27f;
            float byW = w * 0.20f;
            float baseSize = Mathf.Clamp(Mathf.Min(byH, byW), 180f, 410f);
            float scaled = baseSize * GetSizePresetMultiplier(sizePreset);

            // 确保 SafeHalfWidth*2 与 SafeHalfHeight*2 始终小于屏幕宽高的 48%（保留任务栏与飘带摆动余量）
            float maxSafeByScreen = (Mathf.Min(w, h) * 0.48f - 36f) / 1.08f;
            float upperBound = Mathf.Clamp(maxSafeByScreen, 180f, 520f);
            float normalSize = Mathf.Clamp(scaled, 140f, upperBound);
            if (!isWideSleigh) return normalSize;

            // Santa + decorated reindeer + gift sleigh is a wide cinematic horizontal scene — scale up safely!
            float sleighMax = Mathf.Max(260f, Mathf.Min(w * 0.56f, 680f));
            return Mathf.Clamp(normalSize * 1.42f, 260f, sleighMax);
        }

        public void SetDisplaySizeForScreen(Vector2 screenSize, string sizePreset = null)
        {
            if (screenSize.X > 200f && screenSize.Y > 200f)
                _lastKnownScreenSize = screenSize;
            if (!string.IsNullOrEmpty(sizePreset)) _sizePreset = sizePreset;
            _displaySize = ComputeDisplaySizeForScreen(screenSize, _sizePreset, _isSantaSleighSkin);
            UpdateSpriteScale();
        }

        private void UpdateSpriteScale()
        {
            ApplyTextureScale(_spriteA);
            ApplyTextureScale(_spriteB);
        }

        private void ApplyTextureScale(Sprite2D sp)
        {
            if (sp == null || sp.Texture == null) return;
            float maxDim = Mathf.Max(sp.Texture.GetWidth(), sp.Texture.GetHeight());
            if (maxDim <= 0f) return;
            float s = _displaySize / maxDim;
            sp.Scale = new Vector2(s * _facingSign, s);
        }

        public void SetPose(FairyPoseKind pose)
        {
            if (pose == _currentPose) return;
            _currentPose = pose;
            var nextTex = pose switch
            {
                FairyPoseKind.WhipStrike => _texWhip ?? _texIdle,
                FairyPoseKind.OopsSurprised => _texOops ?? _texIdle,
                FairyPoseKind.PickupReach => _texPickup ?? _texIdle,
                _ => _texIdle
            };
            _spriteB.Texture = _spriteA.Texture;
            _spriteB.Modulate = Colors.White;
            _spriteA.Texture = nextTex;
            _spriteA.Modulate = new Color(1, 1, 1, 0);
            _crossfade = 0f;
            UpdateSpriteScale();
        }

        public void SetParticlesEnabled(bool enabled) => _particlesEnabled = enabled;

        public void SetTransformState(Vector2 screenPos, Vector2 velocity, bool faceRight, float dt, float extraTiltRad = 0f)
        {
            _pos = screenPos;
            float targetSign = faceRight ? -1f : 1f;
            if (!Mathf.IsEqualApprox(_facingSign, targetSign))
            {
                _facingSign = targetSign;
                UpdateSpriteScale();
            }

            _hoverPhase += dt;
            float bobY = Mathf.Sin(_hoverPhase * 2.2f) * 8f;
            float breath = 1f + Mathf.Sin(_hoverPhase * 1.9f) * 0.010f;
            float velTilt = Mathf.Clamp(velocity.X * 0.00014f, -0.10f, 0.10f);
            float targetTilt = Mathf.Clamp(velTilt + extraTiltRad, -0.22f, 0.22f);

            Vector2 drawPos = _pos + new Vector2(0f, bobY);
            _spriteA.Position = drawPos;
            _spriteB.Position = drawPos;
            _spriteA.Rotation = Mathf.LerpAngle(_spriteA.Rotation, targetTilt, dt * 6f);
            _spriteB.Rotation = _spriteA.Rotation;

            if (_spriteA.Texture != null)
            {
                float s = (_displaySize / Mathf.Max(_spriteA.Texture.GetWidth(), _spriteA.Texture.GetHeight())) * breath;
                _spriteA.Scale = new Vector2(s * _facingSign, s);
            }
            if (_spriteB.Texture != null)
            {
                float s = (_displaySize / Mathf.Max(_spriteB.Texture.GetWidth(), _spriteB.Texture.GetHeight())) * breath;
                _spriteB.Scale = new Vector2(s * _facingSign, s);
            }

            if (_crossfade < 1f)
            {
                _crossfade = Mathf.Min(1f, _crossfade + dt * 6.5f);
                _spriteA.Modulate = new Color(1, 1, 1, _crossfade);
                _spriteB.Modulate = new Color(1, 1, 1, 1f - _crossfade);
            }

            UpdateSparkles(dt);
            QueueRedraw();
        }

        public void SetWhipRibbonState(bool active, Vector2 targetScreenPos, float extension01)
        {
            _whipActive = active;
            _whipTargetScreenPos = targetScreenPos;
            _whipExtension = Mathf.Clamp(extension01, 0f, 1f);
        }

        public void SetPickupTether(bool active, Vector2 iconPos)
        {
            _tetherActive = active;
            _tetherTargetPos = iconPos;
        }

        public void SetSleighSpriteVisible(bool visible)
        {
            _sleighSpriteVisible = visible;
            if (_spriteA != null) _spriteA.Visible = visible;
            if (_spriteB != null) _spriteB.Visible = visible;
        }

        public void SetSantaGiftGlow(float intensity01) => _santaGiftGlow = Mathf.Clamp(intensity01, 0f, 1f);

        public void SetSantaCargoVisuals(IReadOnlyList<SantaCargoVisual> items)
        {
            _santaCargoVisuals.Clear();
            if (items == null) return;
            for (int i = 0; i < items.Count; i++)
                _santaCargoVisuals.Add(items[i]);
        }

        public void ClearSantaCargoVisuals() => _santaCargoVisuals.Clear();

        public Vector2 GetSantaGiftBoxScreenPos()
        {
            // Measured on 1024x1024 santa_reindeer pose_idle/pose_whip (left-facing): gift opening at UV (0.845, 0.375)
            Vector2 rel = new(0.345f * _displaySize * _facingSign, -0.125f * _displaySize);
            return _spriteA.Position + rel;
        }

        public Vector2 GetSantaWaveHandScreenPos()
        {
            // Measured on 1024x1024 santa_reindeer pose_whip (left-facing): raised waving hand at UV (0.555, 0.310)
            Vector2 rel = new(0.055f * _displaySize * _facingSign, -0.190f * _displaySize);
            return _spriteA.Position + rel;
        }

        /// <summary>
        /// Triggers the magical frost-and-starlight vanish vortex right where a desktop shortcut suddenly disappears.
        /// </summary>
        public void SpawnIconVanishEffect(ImageTexture iconTex, Vector2 slotCenter)
        {
            _vanishEffects.Add(new VanishIconFx
            {
                Texture = iconTex,
                Center = slotCenter,
                Age = 0f,
                Duration = 0.72f
            });
            if (!_particlesEnabled) return;
            Color frostCol = new(0.56f, 0.90f, 1.0f, 1f);
            Color goldCol = new(1.0f, 0.91f, 0.56f, 1f);
            for (int i = 0; i < 16; i++)
            {
                float ang = (float)GD.RandRange(0.0, Math.PI * 2.0);
                float spd = (float)GD.RandRange(55.0, 210.0);
                bool snow = (i % 3 == 0);
                _sparkles.Add(new Sparkle
                {
                    Pos = slotCenter + new Vector2((float)GD.RandRange(-14, 14), (float)GD.RandRange(-14, 14)),
                    Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 35f),
                    Life = 0f,
                    MaxLife = (float)GD.RandRange(0.55, 1.05),
                    Size = (float)GD.RandRange(2.4, 5.6),
                    Tint = (i % 2 == 0) ? frostCol : goldCol,
                    IsSnowflake = snow
                });
            }
        }

        /// <summary>
        /// Triggers the festive auspicious ("显瑞") golden halo, multi-ring shockwave & 8-ray starlight flare
        /// right when a shortcut returns from Santa's open gift box!
        /// </summary>
        public void SpawnIconAuspiciousEffect(Vector2 slotCenter)
        {
            _auspiciousEffects.Add(new AuspiciousRingFx
            {
                Center = slotCenter,
                Age = 0f,
                Duration = 1.15f
            });
            if (!_particlesEnabled) return;
            Color goldCol = new(1.0f, 0.88f, 0.42f, 1f);
            Color rubyCol = new(1.0f, 0.45f, 0.50f, 1f);
            Color whiteCol = new(1.0f, 0.99f, 0.92f, 1f);
            for (int i = 0; i < 24; i++)
            {
                float ang = (float)GD.RandRange(0.0, Math.PI * 2.0);
                float spd = (float)GD.RandRange(45.0, 230.0);
                Color tint = (i % 4 == 0) ? rubyCol : ((i % 3 == 0) ? whiteCol : goldCol);
                _sparkles.Add(new Sparkle
                {
                    Pos = slotCenter + new Vector2((float)GD.RandRange(-12, 12), (float)GD.RandRange(-12, 12)),
                    Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 55f),
                    Life = 0f,
                    MaxLife = (float)GD.RandRange(0.65, 1.25),
                    Size = (float)GD.RandRange(2.6, 6.2),
                    Tint = tint,
                    IsSnowflake = (i % 4 == 1)
                });
            }
        }

        public void SpawnImpactBurst(Vector2 impactPos)
        {
            if (!_particlesEnabled) return;
            for (int i = 0; i < 18; i++)
            {
                float ang = (float)GD.RandRange(0.0, Math.PI * 2.0);
                float spd = (float)GD.RandRange(40.0, 210.0);
                _sparkles.Add(new Sparkle
                {
                    Pos = impactPos + new Vector2((float)GD.RandRange(-16, 16), (float)GD.RandRange(-16, 16)),
                    Vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd - 30f),
                    Life = 0f,
                    MaxLife = (float)GD.RandRange(0.45, 0.95),
                    Size = (float)GD.RandRange(2.5, 6.0),
                    Tint = _particleGlowCol,
                    IsSnowflake = _isSantaSleighSkin && (i % 3 == 0)
                });
            }
        }

        /// <summary>
        /// Updates the standalone leaping Jade Rabbit sprite for the Chang'e skin choreography.
        /// </summary>
        public void SetRabbitSpriteState(bool visible, Vector2 screenPos, bool faceRight, float rotRad = 0f, float stretchX = 1f, float stretchY = 1f, float alpha = 1f)
        {
            _rabbitVisible = visible && _texRabbit != null;
            _rabbitScreenPos = screenPos;
            if (_rabbitSprite == null) return;
            if (!_rabbitVisible)
            {
                _rabbitSprite.Visible = false;
                return;
            }
            if (_rabbitSprite.Texture != _texRabbit)
                _rabbitSprite.Texture = _texRabbit;

            float maxDim = Mathf.Max(_texRabbit.GetWidth(), _texRabbit.GetHeight());
            float targetPx = Mathf.Clamp(_displaySize * 0.255f, 52f, 128f);
            float baseScale = maxDim > 0f ? targetPx / maxDim : 0.2f;
            float sign = faceRight ? -1f : 1f; // pet_rabbit.png natively faces left

            _rabbitSprite.Visible = true;
            _rabbitSprite.Position = screenPos;
            _rabbitSprite.Rotation = rotRad;
            _rabbitSprite.Scale = new Vector2(baseScale * sign * stretchX, baseScale * stretchY);
            _rabbitSprite.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(alpha, 0f, 1f));
        }

        public void SetRabbitHidden()
        {
            _rabbitVisible = false;
            if (_rabbitSprite != null) _rabbitSprite.Visible = false;
        }

        /// <summary>
        /// Computes a smooth parabolic leap point from start to end with peak elevation arcHeight.
        /// </summary>
        public static Vector2 ComputeParabolicLeap(Vector2 start, Vector2 end, float t01, float arcHeight)
        {
            float t = Mathf.Clamp(t01, 0f, 1f);
            Vector2 linear = start.Lerp(end, t);
            float lift = Mathf.Sin(t * Mathf.Pi) * arcHeight;
            return new Vector2(linear.X, linear.Y - lift);
        }

        /// <summary>
        /// Orders up to maxCount target indices into a smooth nearest-neighbor continuous running path
        /// starting from startPos so the Jade Rabbit dashes naturally from shortcut to shortcut.
        /// </summary>
        public static List<int> OrderIndicesByNearestNeighbor(Vector2 startPos, IReadOnlyList<Vector2> points, int maxCount)
        {
            var route = new List<int>();
            if (points == null || points.Count == 0 || maxCount <= 0) return route;
            int limit = Math.Min(maxCount, points.Count);
            bool[] used = new bool[points.Count];
            Vector2 cur = startPos;
            for (int step = 0; step < limit; step++)
            {
                int bestIdx = -1;
                float bestDistSq = float.MaxValue;
                for (int i = 0; i < points.Count; i++)
                {
                    if (used[i]) continue;
                    float dSq = cur.DistanceSquaredTo(points[i]);
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestIdx = i;
                    }
                }
                if (bestIdx < 0) break;
                used[bestIdx] = true;
                route.Add(bestIdx);
                cur = points[bestIdx];
            }
            return route;
        }

        /// <summary>
        /// Screen-space position of Chang'e's arms where the Jade Rabbit leaps out from and hops back into.
        /// </summary>
        public Vector2 GetEmbraceChestScreenPos()
        {
            Vector2 rel = new(-0.045f * _displaySize * _facingSign, -0.105f * _displaySize);
            return _spriteA.Position + rel;
        }

        /// <summary>
        /// Returns the exact screen-space position of the fairy's outstretched open palm in pose_pickup.png
        /// so she physically grabs and carries each fallen icon right in her hand (Screenshot 2!).
        /// </summary>
        public Vector2 GetOutstretchedHandScreenPos()
        {
            Vector2 rel = _isJadeRabbitSkin
                ? new Vector2(-0.265f * _displaySize * _facingSign, -0.220f * _displaySize)
                : new Vector2(-0.315f * _displaySize * _facingSign, -0.255f * _displaySize);
            return _spriteA.Position + rel;
        }

        public Vector2 GetHandOffsetFromBodyCenter(bool faceRight)
        {
            float sign = faceRight ? -1f : 1f;
            return _isJadeRabbitSkin
                ? new Vector2(-0.265f * _displaySize * sign, -0.220f * _displaySize)
                : new Vector2(-0.315f * _displaySize * sign, -0.255f * _displaySize);
        }

        private void UpdateSparkles(float dt)
        {
            // Advance vanish & auspicious ring effects
            for (int i = _vanishEffects.Count - 1; i >= 0; i--)
            {
                var fx = _vanishEffects[i];
                fx.Age += dt;
                if (fx.Age >= fx.Duration) _vanishEffects.RemoveAt(i);
                else _vanishEffects[i] = fx;
            }
            for (int i = _auspiciousEffects.Count - 1; i >= 0; i--)
            {
                var fx = _auspiciousEffects[i];
                fx.Age += dt;
                if (fx.Age >= fx.Duration) _auspiciousEffects.RemoveAt(i);
                else _auspiciousEffects[i] = fx;
            }

            if (_particlesEnabled)
            {
                if (_sleighSpriteVisible)
                {
                    _sparkleSpawnTimer += dt;
                    float interval = _whipActive ? 0.025f : (_isSantaSleighSkin ? 0.045f : 0.09f);
                    if (_sparkleSpawnTimer >= interval && _sparkles.Count < 220)
                    {
                        _sparkleSpawnTimer = 0f;
                        Vector2 origin = _whipActive
                            ? _spriteA.Position.Lerp(_whipTargetScreenPos, Mathf.Clamp(_whipExtension, 0.1f, 1f))
                            : (_isSantaSleighSkin
                                ? _spriteA.Position + new Vector2((float)GD.RandRange(-_displaySize * 0.35f, _displaySize * 0.38f), (float)GD.RandRange(-_displaySize * 0.18f, _displaySize * 0.22f))
                                : _spriteA.Position + new Vector2((float)GD.RandRange(-90, 90), (float)GD.RandRange(-80, 80)));
                        _sparkles.Add(new Sparkle
                        {
                            Pos = origin + new Vector2((float)GD.RandRange(-18, 18), (float)GD.RandRange(-18, 18)),
                            Vel = _isSantaSleighSkin
                                ? new Vector2((float)GD.RandRange(-36, 36), (float)GD.RandRange(14, 52))
                                : new Vector2((float)GD.RandRange(-28, 28), (float)GD.RandRange(-45, -8)),
                            Life = 0f,
                            MaxLife = (float)GD.RandRange(0.55, 1.25),
                            Size = (float)GD.RandRange(2.0, 4.8),
                            Tint = _particleGlowCol,
                            IsSnowflake = _isSantaSleighSkin && (GD.Randi() % 3 == 0)
                        });
                    }
                }

                // Gentle ambient winter snowflakes across the desktop in Santa Sleigh mode
                if (_isSantaSleighSkin && _sparkles.Count < 220)
                {
                    _snowSpawnTimer += dt;
                    if (_snowSpawnTimer >= 0.22f)
                    {
                        _snowSpawnTimer = 0f;
                        _sparkles.Add(new Sparkle
                        {
                            Pos = new Vector2((float)GD.RandRange(20, Math.Max(400, _lastKnownScreenSize.X - 20)), -12f),
                            Vel = new Vector2((float)GD.RandRange(-28, 28), (float)GD.RandRange(48, 95)),
                            Life = 0f,
                            MaxLife = (float)GD.RandRange(3.0, 5.5),
                            Size = (float)GD.RandRange(2.4, 5.2),
                            Tint = new Color(0.92f, 0.97f, 1.0f, 0.92f),
                            IsSnowflake = true
                        });
                    }
                }

                // Soft moonlit sparkle trail behind the leaping Jade Rabbit
                if (_rabbitVisible && _sparkles.Count < 220)
                {
                    _rabbitSparkleTimer += dt;
                    if (_rabbitSparkleTimer >= 0.035f)
                    {
                        _rabbitSparkleTimer = 0f;
                        _sparkles.Add(new Sparkle
                        {
                            Pos = _rabbitScreenPos + new Vector2((float)GD.RandRange(-14, 14), (float)GD.RandRange(-10, 14)),
                            Vel = new Vector2((float)GD.RandRange(-24, 24), (float)GD.RandRange(-36, 12)),
                            Life = 0f,
                            MaxLife = (float)GD.RandRange(0.35, 0.72),
                            Size = (float)GD.RandRange(2.0, 4.2),
                            Tint = _particleGlowCol,
                            IsSnowflake = false
                        });
                    }
                }
            }

            for (int i = _sparkles.Count - 1; i >= 0; i--)
            {
                var sp = _sparkles[i];
                sp.Life += dt;
                if (sp.Life >= sp.MaxLife) { _sparkles.RemoveAt(i); continue; }
                sp.Pos += sp.Vel * dt;
                if (!sp.IsSnowflake)
                    sp.Vel *= Mathf.Pow(0.4f, dt);
                else
                    sp.Pos.X += Mathf.Sin(_hoverPhase * 2.1f + i) * 18f * dt;
                _sparkles[i] = sp;
            }
        }

        public override void _Draw()
        {
            if (!Visible || _texIdle == null) return;

            // Draw the 3 iconic long translucent Dunhuang silk ribbons shooting across the desktop (skip for Jade Rabbit & Santa Sleigh skins!)
            if (!_isJadeRabbitSkin && !_isSantaSleighSkin && _whipExtension > 0.02f)
            {
                Vector2 center = _spriteA.Position;
                Vector2 anchorTop = center + new Vector2(-0.18f * _displaySize * _facingSign, -0.05f * _displaySize);
                Vector2 anchorMid = center + new Vector2(-0.22f * _displaySize * _facingSign, 0.02f * _displaySize);
                Vector2 anchorBot = center + new Vector2(-0.15f * _displaySize * _facingSign, 0.09f * _displaySize);

                // 3 long parallel-undulating ribbons: Amber-Terracotta (top), Celadon-Jade (middle), Apricot-Gold (bottom)
                DrawSilkRibbon(anchorTop, _whipTargetScreenPos + new Vector2(0f, -26f), _whipExtension,
                    _ribbonTopCol, new Color(0.98f, 0.84f, 0.55f, 0.72f), 26f, 0.0f);
                DrawSilkRibbon(anchorMid, _whipTargetScreenPos, _whipExtension,
                    _ribbonMidCol, new Color(0.86f, 0.94f, 0.90f, 0.68f), 24f, 1.8f);
                DrawSilkRibbon(anchorBot, _whipTargetScreenPos + new Vector2(0f, 28f), _whipExtension,
                    _ribbonBotCol, new Color(0.98f, 0.82f, 0.52f, 0.68f), 22f, 3.4f);
            }

            // Draw delicate golden silk thread from outstretched palm to icon when reaching extreme top/bottom slots
            if (_tetherActive)
            {
                Vector2 palm = GetOutstretchedHandScreenPos();
                if (palm.DistanceTo(_tetherTargetPos) > 18f)
                {
                    DrawSilkRibbon(palm, _tetherTargetPos, 1.0f,
                        new Color(_particleGlowCol.R, _particleGlowCol.G, _particleGlowCol.B, 0.45f),
                        new Color(1.0f, 0.94f, 0.72f, 0.75f), 7f, 1.1f);
                }
            }

            // Santa Sleigh: golden radiance fanning out of the open Christmas gift box!
            if (_isSantaSleighSkin && _sleighSpriteVisible && _santaGiftGlow > 0.02f)
            {
                Vector2 boxPos = GetSantaGiftBoxScreenPos();
                float g = _santaGiftGlow;
                DrawCircle(boxPos, 72f * g, new Color(1.0f, 0.88f, 0.42f, 0.16f * g));
                DrawCircle(boxPos, 40f * g, new Color(1.0f, 0.95f, 0.68f, 0.30f * g));
                for (int ray = 0; ray < 7; ray++)
                {
                    float ang = -Mathf.Pi * 0.88f + ray * (Mathf.Pi * 0.76f / 6f) + Mathf.Sin(_hoverPhase * 3.0f + ray) * 0.06f;
                    float len = (88f + (ray % 2) * 34f) * g;
                    Vector2 dir = new(Mathf.Cos(ang), Mathf.Sin(ang));
                    DrawLine(boxPos, boxPos + dir * len, new Color(1.0f, 0.92f, 0.52f, 0.44f * g), 3.6f, true);
                    DrawLine(boxPos, boxPos + dir * (len * 0.72f), new Color(1.0f, 0.99f, 0.88f, 0.62f * g), 1.6f, true);
                }
            }

            // Santa Sleigh: stolen desktop shortcut icons visibly nestled in the sleigh gift box or flying back with golden comet ribbons!
            if (_santaCargoVisuals.Count > 0)
            {
                for (int i = 0; i < _santaCargoVisuals.Count; i++)
                {
                    var item = _santaCargoVisuals[i];
                    if (item.Alpha <= 0.01f) continue;

                    if (item.IsFlying)
                    {
                        Vector2 tailPt = item.Pos.Lerp(item.TrailStart, 0.24f);
                        DrawLine(tailPt, item.Pos, new Color(1.0f, 0.88f, 0.40f, 0.45f * item.Alpha), 7.0f, true);
                        DrawLine(item.Pos.Lerp(item.TrailStart, 0.12f), item.Pos, new Color(1.0f, 0.98f, 0.84f, 0.78f * item.Alpha), 2.8f, true);
                    }

                    // Warm golden gift halo behind each cargo shortcut
                    float haloR = (item.IsFlying ? 32f : 22f) * item.Scale;
                    DrawCircle(item.Pos, haloR, new Color(1.0f, 0.89f, 0.46f, (item.IsFlying ? 0.34f : 0.22f) * item.Alpha));

                    if (item.Texture != null)
                    {
                        float iconSz = 44f * item.Scale;
                        var dstRect = new Rect2(item.Pos - new Vector2(iconSz * 0.5f, iconSz * 0.5f), new Vector2(iconSz, iconSz));
                        DrawTextureRect(item.Texture, dstRect, false, new Color(1f, 1f, 1f, item.Alpha));
                    }
                }
            }

            // Magical Vanish Vortex VFX (when desktop shortcuts suddenly vanish!)
            for (int i = 0; i < _vanishEffects.Count; i++)
            {
                var fx = _vanishEffects[i];
                float t = Mathf.Clamp(fx.Age / fx.Duration, 0f, 1f);
                float invT = 1f - t;

                // Expanding frost-cyan & starlight-gold magic rings
                DrawArc(fx.Center, 16f + t * 58f, 0f, Mathf.Tau, 28, new Color(0.50f, 0.88f, 1.0f, invT * 0.85f), 2.8f, true);
                DrawArc(fx.Center, 10f + t * 38f, 0f, Mathf.Tau, 24, new Color(1.0f, 0.90f, 0.52f, invT * 0.90f), 2.0f, true);

                // Shrinking & lifting icon dissolving into magic vortex
                if (fx.Texture != null && t < 0.78f)
                {
                    float st = t / 0.78f;
                    float scale = st < 0.22f ? (1f + st * 0.8f) : Mathf.Max(0.01f, (1f - (st - 0.22f) / 0.78f) * 1.18f);
                    float sz = 48f * scale;
                    Vector2 liftPos = fx.Center + new Vector2(0f, -18f * st);
                    DrawTextureRect(fx.Texture, new Rect2(liftPos - new Vector2(sz * 0.5f, sz * 0.5f), new Vector2(sz, sz)),
                        false, new Color(0.85f, 0.96f, 1.0f, 1f - st * 0.92f));
                }

                // Bright central magic twinkle flash as icon disappears
                float flashEnv = Mathf.Sin(t * Mathf.Pi);
                DrawStarGlint(fx.Center, 34f * flashEnv, t * 2.4f, new Color(0.75f, 0.96f, 1.0f, flashEnv * 0.95f));
            }

            // Auspicious ("显瑞") Reappearance VFX (multi-ring golden shockwave + 8-ray holiday starlight!)
            for (int i = 0; i < _auspiciousEffects.Count; i++)
            {
                var fx = _auspiciousEffects[i];
                float t = Mathf.Clamp(fx.Age / fx.Duration, 0f, 1f);
                float invT = 1f - t;
                float pulse = Mathf.Sin(t * Mathf.Pi);

                // Warm golden auspicious aura behind/around restored icon
                DrawCircle(fx.Center, 28f + pulse * 26f, new Color(1.0f, 0.91f, 0.48f, pulse * 0.34f));
                // 3 layered expanding festive rings (Gold, Ruby, Starlight White)
                DrawArc(fx.Center, 14f + t * 76f, 0f, Mathf.Tau, 32, new Color(1.0f, 0.85f, 0.32f, invT * 0.92f), 3.2f, true);
                DrawArc(fx.Center, 10f + t * 56f, 0f, Mathf.Tau, 28, new Color(0.98f, 0.34f, 0.40f, invT * 0.78f), 2.2f, true);
                DrawArc(fx.Center, 8f + t * 40f, 0f, Mathf.Tau, 24, new Color(1.0f, 0.99f, 0.90f, invT * 0.95f), 1.8f, true);

                // Rotating 8-point auspicious starlight flare
                DrawStarGlint(fx.Center, 54f * pulse, t * 1.4f, new Color(1.0f, 0.94f, 0.62f, pulse * 0.95f));
                DrawStarGlint(fx.Center, 36f * pulse, -t * 1.4f + Mathf.Pi * 0.25f, new Color(1.0f, 1.0f, 0.95f, pulse * 0.88f));
            }

            // Draw soft stardust sparkles & crisp winter snowflakes
            foreach (var sp in _sparkles)
            {
                float alpha = Mathf.Sin((sp.Life / sp.MaxLife) * Mathf.Pi);
                Color baseTint = sp.Tint.A > 0.01f ? sp.Tint : _particleGlowCol;
                if (sp.IsSnowflake)
                {
                    var snowCol = new Color(0.94f, 0.98f, 1.0f, alpha * 0.90f);
                    float r = sp.Size * 1.45f;
                    for (int k = 0; k < 3; k++)
                    {
                        float a = k * (Mathf.Pi / 3f) + sp.Life * 0.8f;
                        Vector2 d = new(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                        DrawLine(sp.Pos - d, sp.Pos + d, snowCol, 1.3f, true);
                    }
                    DrawCircle(sp.Pos, sp.Size * 0.45f, snowCol);
                }
                else
                {
                    var glowCol = new Color(baseTint.R, baseTint.G, baseTint.B, alpha * 0.42f);
                    var coreCol = new Color(1.0f, 0.97f, 0.86f, alpha * 0.92f);
                    DrawCircle(sp.Pos, sp.Size * 2.0f, glowCol);
                    DrawCircle(sp.Pos, sp.Size * 0.85f, coreCol);
                }
            }
        }

        private void DrawStarGlint(Vector2 center, float radius, float rotRad, Color col)
        {
            if (radius <= 2f || col.A <= 0.02f) return;
            for (int k = 0; k < 4; k++)
            {
                float a = rotRad + k * (Mathf.Pi * 0.5f);
                Vector2 dir = new(Mathf.Cos(a), Mathf.Sin(a));
                DrawLine(center - dir * radius, center + dir * radius, col, 2.2f, true);
            }
            DrawCircle(center, radius * 0.16f, new Color(1f, 1f, 1f, col.A));
        }

        private void DrawSilkRibbon(Vector2 start, Vector2 fullEnd, float ext01, Color bodyCol, Color edgeGoldCol, float maxHalfWidth, float phaseOffset)
        {
            const int segs = RibbonSegs;
            Vector2 tip = start.Lerp(fullEnd, ext01);
            Vector2 delta = tip - start;
            float len = delta.Length();
            if (len < 12f) return;

            Vector2 dir = delta / len;
            Vector2 perp = new(-dir.Y, dir.X);

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float waveEnv = Mathf.Sin(t * Mathf.Pi) * (0.4f + 0.6f * ext01);
                float wave = Mathf.Sin(t * 7.5f - _hoverPhase * 11.0f + phaseOffset) * 24f * waveEnv
                           + Mathf.Cos(t * 13.0f - _hoverPhase * 15.0f + phaseOffset) * 7f * waveEnv;
                Vector2 p = start.Lerp(tip, t) + perp * wave;

                float twistWidth = maxHalfWidth * (0.55f + 0.45f * Mathf.Abs(Mathf.Cos(t * 4.2f - _hoverPhase * 4.0f + phaseOffset)));
                float taper = (0.45f + 0.55f * Mathf.Sin(t * Mathf.Pi * 0.85f + 0.25f));
                float hw = twistWidth * taper;

                _ribbonTopEdge[i] = p + perp * hw;
                _ribbonBotEdge[i] = p - perp * hw;

                float edgeAlpha = bodyCol.A * (1f - t * 0.22f) * Mathf.Clamp(ext01 * 2.5f, 0f, 1f);
                var c = new Color(bodyCol.R, bodyCol.G, bodyCol.B, edgeAlpha);
                _ribbonPolyPts[i] = _ribbonTopEdge[i];
                _ribbonPolyCols[i] = c;
                _ribbonPolyPts[(segs + 1) * 2 - 1 - i] = _ribbonBotEdge[i];
                _ribbonPolyCols[(segs + 1) * 2 - 1 - i] = c;
            }

            DrawPolygon(_ribbonPolyPts, _ribbonPolyCols);
            var trimCol = new Color(edgeGoldCol.R, edgeGoldCol.G, edgeGoldCol.B, edgeGoldCol.A * Mathf.Clamp(ext01 * 2.2f, 0f, 1f));
            DrawPolyline(_ribbonTopEdge, trimCol, 1.6f, true);
            DrawPolyline(_ribbonBotEdge, trimCol, 1.6f, true);
        }
    }
}
