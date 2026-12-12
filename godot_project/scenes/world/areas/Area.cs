using Godot;

namespace RNGtheGame.Godot.Scenes.World
{
    /// <summary>
    /// The base script every overworld area uses (a route, a town, a camp). An area is a
    /// bounded rectangle from (0,0) to Size: the player can't walk out of it except through
    /// an exit, and the camera stops at its edges.
    ///
    /// Until real tile art exists it draws a placeholder ground with a tile grid (so you can
    /// see the camera moving) - this also shows in the editor, since it's a [Tool] script.
    ///
    /// Spawn points are Marker2D children of a "SpawnPoints" node, found by name:
    /// "Default" for starting the game or loading, and later one per exit ("FromRoute2").
    /// Enemy spots are Marker2D children of an "EnemySpawns" node (GetEnemyMarkers).
    ///
    /// Still to come here (see docs/godot_frontend_plan.md): the MapNode this area is,
    /// its exits, and SpawnOverworldEncounters() when the player arrives.
    /// </summary>
    [Tool]
    public partial class Area : Node2D
    {
        private Vector2 _size = new(3200, 1800);
        private Color _groundColor = new(0.33f, 0.52f, 0.3f);
        private int _tileSize = 64;

        /// <summary>The walkable size in pixels (the 1920x1080 layout's pixels).</summary>
        [Export]
        public Vector2 Size
        {
            get => _size;
            set { _size = value; QueueRedraw(); }
        }

        [Export]
        public Color GroundColor
        {
            get => _groundColor;
            set { _groundColor = value; QueueRedraw(); }
        }

        /// <summary>The placeholder grid's square size - roughly one future tile.</summary>
        [Export]
        public int TileSize
        {
            get => _tileSize;
            set { _tileSize = Mathf.Max(8, value); QueueRedraw(); }
        }

        /// <summary>The area's bounds in world pixels.</summary>
        public Rect2 Bounds => new(GlobalPosition, _size);

        public override void _Ready()
        {
            // The edge walls exist only in the running game, not as editor nodes
            if (!Engine.IsEditorHint())
                BuildEdgeWalls();
        }

        /// <summary>Where to put the player arriving by <paramref name="spawnName"/> (falls back to "Default", then the middle).</summary>
        public Vector2 GetSpawnPoint(string spawnName = "Default")
        {
            var spawns = GetNodeOrNull<Node>("SpawnPoints");
            var marker = spawns?.GetNodeOrNull<Marker2D>(spawnName) ?? spawns?.GetNodeOrNull<Marker2D>("Default");
            return marker?.GlobalPosition ?? GlobalPosition + _size / 2f;
        }

        /// <summary>
        /// The hand-placed enemy spots: Marker2D children of an "EnemySpawns" node. World puts
        /// one overworld enemy on each (until it's been fought).
        /// </summary>
        public System.Collections.Generic.IEnumerable<Marker2D> GetEnemyMarkers()
        {
            var spawns = GetNodeOrNull<Node>("EnemySpawns");
            if (spawns == null) yield break;
            foreach (var child in spawns.GetChildren())
                if (child is Marker2D marker) yield return marker;
        }

        public override void _Draw()
        {
            DrawRect(new Rect2(Vector2.Zero, _size), _groundColor);

            // Faint grid lines, slightly stronger every 4th one
            var thin = _groundColor.Darkened(0.12f);
            var thick = _groundColor.Darkened(0.25f);
            for (int i = 0, x = 0; x <= _size.X; x += _tileSize, i++)
                DrawLine(new Vector2(x, 0), new Vector2(x, _size.Y), i % 4 == 0 ? thick : thin, i % 4 == 0 ? 2f : 1f);
            for (int i = 0, y = 0; y <= _size.Y; y += _tileSize, i++)
                DrawLine(new Vector2(0, y), new Vector2(_size.X, y), i % 4 == 0 ? thick : thin, i % 4 == 0 ? 2f : 1f);

            // A darker border so the edge of the area reads clearly
            DrawRect(new Rect2(Vector2.Zero, _size), _groundColor.Darkened(0.5f), filled: false, width: 6f);
        }

        // Four thick invisible walls just outside the edges, on the "world" layer
        private void BuildEdgeWalls()
        {
            const float thickness = 200f;
            var walls = new StaticBody2D { Name = "EdgeWalls", CollisionLayer = 1, CollisionMask = 0 };
            AddChild(walls);

            AddWall(walls, new Rect2(-thickness, -thickness, _size.X + thickness * 2, thickness));  // Top
            AddWall(walls, new Rect2(-thickness, _size.Y, _size.X + thickness * 2, thickness));     // Bottom
            AddWall(walls, new Rect2(-thickness, 0, thickness, _size.Y));                           // Left
            AddWall(walls, new Rect2(_size.X, 0, thickness, _size.Y));                              // Right
        }

        private static void AddWall(StaticBody2D body, Rect2 rect)
        {
            body.AddChild(new CollisionShape2D
            {
                Shape = new RectangleShape2D { Size = rect.Size },
                Position = rect.GetCenter(),
            });
        }
    }
}
