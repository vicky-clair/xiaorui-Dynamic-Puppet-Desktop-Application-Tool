using System;
using Godot;

namespace FeitianDesktop
{
    /// <summary>
    /// Physics-driven fallen desktop icon:
    /// - Preserves crisp 1:1 original icon aspect ratio (ZERO squash/stretch deformation!)
    /// - Displays ONLY the icon image without text label while fallen
    /// - Lands cleanly at a randomized unobstructed floor height strictly above the Windows Taskbar
    /// - Supports mouse grab, drag, and fling + golden-arc Bezier restoration to exact original coordinates
    /// </summary>
    public partial class DesktopIconBody : Node2D
    {
        public RealDesktopIcon SourceIcon { get; private set; }
        public bool IsRestoring { get; private set; }
        public bool IsBeingCarried { get; private set; }
        public bool IsBeingDragged { get; private set; }
        public event Action<DesktopIconBody> OnRestoreCompleted;

        private Sprite2D _sprite;
        private Vector2 _velocity;
        private float _angularVel;

        private float _restFloorY;
        private float _restTargetX;
        private bool _hasAutoRollTarget;
        private float _boundsWidth;
        private float _boundsTop = 52f;
        private const float EdgeMarginX = 52f;

        private Vector2 _dragOffset;
        private Vector2 _dragVelocity;
        private Vector2 _prevDragPos;

        private Vector2 _restoreStartPos;
        private float _restoreStartRot;
        private float _restoreTime;
        private const float RestoreDuration = 0.85f;
        private const float Gravity = 1480f;
        private const float IconRadius = 26f;

        public Vector2 TargetRestSpot => new(_restTargetX, _restFloorY);

        public void Initialize(RealDesktopIcon icon, Vector2 initialVelocity, Vector2 targetRestSpot, float screenWidth)
        {
            SourceIcon = icon;
            GlobalPosition = icon.OriginalPos + new Vector2(24f, 24f);
            _restTargetX = Mathf.Clamp(targetRestSpot.X, EdgeMarginX, Mathf.Max(EdgeMarginX + 10f, screenWidth - EdgeMarginX));
            _restFloorY = targetRestSpot.Y;
            _hasAutoRollTarget = true;
            _boundsWidth = Mathf.Max(200f, screenWidth);

            // Calculate horizontal launch velocity so the icon naturally arcs & rolls toward its non-overlapping rest spot!
            float fallDy = Mathf.Max(80f, _restFloorY - GlobalPosition.Y);
            float approxAirTime = Mathf.Sqrt(2f * fallDy / Gravity) + 0.35f;
            float desiredVx = Mathf.Clamp((_restTargetX - GlobalPosition.X) / Mathf.Max(0.55f, approxAirTime * 1.15f), -420f, 420f);
            _velocity = new Vector2(desiredVx, initialVelocity.Y);
            _angularVel = Mathf.Clamp(desiredVx * 0.022f, -8.5f, 8.5f);

            // Crisp 1:1 aspect-ratio sprite ONLY — NO text label, NO squash/stretch deformation!
            _sprite = new Sprite2D
            {
                Texture = icon.IconTexture,
                Centered = true,
                TextureFilter = TextureFilterEnum.Linear
            };
            if (icon.IconTexture != null)
            {
                int w = icon.IconTexture.GetWidth();
                int h = icon.IconTexture.GetHeight();
                float maxDim = Mathf.Max(w, h);
                if (maxDim > 0f)
                {
                    float uniformScale = 48f / maxDim;
                    _sprite.Scale = new Vector2(uniformScale, uniformScale);
                }
            }
            AddChild(_sprite);
        }

        public bool ContainsScreenPoint(Vector2 pt) => GlobalPosition.DistanceTo(pt) <= 38f;

        public void StartDrag(Vector2 mousePos)
        {
            if (IsRestoring || IsBeingCarried) return;
            IsBeingDragged = true;
            _hasAutoRollTarget = false;
            _dragOffset = GlobalPosition - mousePos;
            _prevDragPos = GlobalPosition;
            _dragVelocity = Vector2.Zero;
            _velocity = Vector2.Zero;
            _angularVel = 0f;
        }

        public void EndDrag()
        {
            if (!IsBeingDragged) return;
            IsBeingDragged = false;
            _velocity = new Vector2(
                Mathf.Clamp(_dragVelocity.X, -1300f, 1300f),
                Mathf.Clamp(_dragVelocity.Y, -1300f, 1300f)
            );
            _angularVel = Mathf.Clamp(_dragVelocity.X * 0.012f, -10f, 10f);
        }

        /// <summary>
        /// Latches the fallen icon right into the fairy's outstretched hand so she physically carries it back!
        /// </summary>
        public void AttachToFairyHand()
        {
            IsBeingDragged = false;
            IsRestoring = false;
            IsBeingCarried = true;
            _velocity = Vector2.Zero;
            _angularVel = 0f;
            Modulate = new Color(1.08f, 1.04f, 0.92f, 1f);
        }

        /// <summary>
        /// Safely releases a carried icon back into gravity/physics if pickup choreography is interrupted.
        /// </summary>
        public void DetachFromFairyHand()
        {
            if (!IsBeingCarried) return;
            IsBeingCarried = false;
            IsBeingDragged = false;
            IsRestoring = false;
            _hasAutoRollTarget = false;
            _velocity = new Vector2(0f, 40f);
            _angularVel = 0f;
            Modulate = Colors.White;
        }

        public void SetCarriedScreenPos(Vector2 handPos, float dt)
        {
            GlobalPosition = GlobalPosition.Lerp(handPos, Mathf.Clamp(dt * 24f, 0f, 1f));
            Rotation = Mathf.LerpAngle(Rotation, 0f, Mathf.Clamp(dt * 12f, 0f, 1f));
        }

        public void CompleteHandPlacement()
        {
            IsBeingCarried = false;
            IsRestoring = false;
            OnRestoreCompleted?.Invoke(this);
            QueueFree();
        }

        public void BeginRestore()
        {
            if (IsRestoring) return;
            IsBeingDragged = false;
            IsRestoring = true;
            _restoreStartPos = GlobalPosition;
            _restoreStartRot = Rotation;
            _restoreTime = 0f;
            Modulate = new Color(1.12f, 1.04f, 0.85f, 1f);
        }

        public override void _Process(double delta)
        {
            float dt = Mathf.Min((float)delta, 0.05f);

            if (IsBeingCarried)
                return;

            if (IsBeingDragged)
            {
                Vector2 target = GetViewport().GetMousePosition() + _dragOffset;
                target.X = Mathf.Clamp(target.X, EdgeMarginX, _boundsWidth - EdgeMarginX);
                target.Y = Mathf.Clamp(target.Y, _boundsTop, _restFloorY);
                _dragVelocity = dt > 0.0001f ? (target - _prevDragPos) / dt : Vector2.Zero;
                _prevDragPos = target;
                GlobalPosition = target;
                Rotation = Mathf.LerpAngle(Rotation, Mathf.Clamp(_dragVelocity.X * 0.0004f, -0.35f, 0.35f), dt * 10f);
                return;
            }

            if (IsRestoring)
            {
                _restoreTime += dt;
                float t = Mathf.Clamp(_restoreTime / RestoreDuration, 0f, 1f);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                Vector2 targetPos = SourceIcon.OriginalPos + new Vector2(24f, 24f);
                Vector2 midCtrl = (_restoreStartPos + targetPos) * 0.5f + new Vector2(0f, -140f);
                GlobalPosition = _restoreStartPos.Lerp(midCtrl, ease).Lerp(midCtrl.Lerp(targetPos, ease), ease);
                Rotation = Mathf.LerpAngle(_restoreStartRot, 0f, ease);
                Modulate = new Color(1.12f, 1.04f, 0.85f, 1f).Lerp(Colors.White, ease);

                if (t >= 1f)
                {
                    OnRestoreCompleted?.Invoke(this);
                    QueueFree();
                }
                return;
            }

            // Crisp custom 2D gravity + bounce strictly above the Windows Taskbar (zero deformation, zero clipping!)
            _velocity.Y += Gravity * dt;
            Vector2 pos = GlobalPosition + _velocity * dt;
            Rotation += _angularVel * dt;

            // Left / right screen borders with generous margin so icons never clip off screen edges
            if (pos.X < EdgeMarginX)
            {
                pos.X = EdgeMarginX;
                _velocity.X = Mathf.Abs(_velocity.X) * 0.55f;
                _angularVel = -_angularVel * 0.6f;
            }
            else if (pos.X > _boundsWidth - EdgeMarginX)
            {
                pos.X = _boundsWidth - EdgeMarginX;
                _velocity.X = -Mathf.Abs(_velocity.X) * 0.55f;
                _angularVel = -_angularVel * 0.6f;
            }

            // Top border
            if (pos.Y < _boundsTop)
            {
                pos.Y = _boundsTop;
                _velocity.Y = Mathf.Abs(_velocity.Y) * 0.4f;
            }

            // Randomized unobstructed floor strictly above Taskbar — with smooth rolling into non-overlapping open spot!
            if (pos.Y >= _restFloorY)
            {
                pos.Y = _restFloorY;
                if (Mathf.Abs(_velocity.Y) > 75f)
                {
                    _velocity.Y = -Mathf.Abs(_velocity.Y) * 0.38f;
                    if (_hasAutoRollTarget)
                    {
                        float dx = _restTargetX - pos.X;
                        _velocity.X = Mathf.Lerp(_velocity.X, Mathf.Clamp(dx * 2.1f, -260f, 260f), 0.55f);
                    }
                    else
                    {
                        _velocity.X *= 0.80f;
                    }
                    _angularVel = _velocity.X / IconRadius;
                }
                else
                {
                    _velocity.Y = 0f;
                    if (_hasAutoRollTarget)
                    {
                        float dx = _restTargetX - pos.X;
                        if (Mathf.Abs(dx) > 4f)
                        {
                            float rollVx = Mathf.Clamp(dx * 3.4f, -240f, 240f);
                            _velocity.X = Mathf.Lerp(_velocity.X, rollVx, Mathf.Clamp(dt * 8f, 0f, 1f));
                            _angularVel = _velocity.X / IconRadius;
                        }
                        else
                        {
                            pos.X = _restTargetX;
                            _velocity.X = 0f;
                            _angularVel = 0f;
                            _hasAutoRollTarget = false;
                        }
                    }
                    else
                    {
                        _velocity.X *= Mathf.Pow(0.06f, dt);
                        _angularVel *= Mathf.Pow(0.05f, dt);
                        if (Mathf.Abs(_velocity.X) < 8f) _velocity.X = 0f;
                        if (Mathf.Abs(_angularVel) < 0.08f) _angularVel = 0f;
                    }
                }
            }

            GlobalPosition = pos;
        }
    }
}
