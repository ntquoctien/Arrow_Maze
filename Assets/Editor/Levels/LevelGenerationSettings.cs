using System;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // Densities are shares of the allowed cells. Depth and free ratio steer the search. They are not accept rules.
    [Serializable]
    public sealed class LevelGenerationProfile
    {
        public string Name;
        public DifficultyTier Tier;
        public int Width, Height, ArrowCount;
        public double StageADensity, TargetDensity, MinDensity, MaxDensity;
        public int TargetDepth;
        public double TargetFreeRatio, TurnProbability;

        private LevelGenerationProfile(string name, DifficultyTier tier, int width, int height, int arrows,
            double stageA, double target, double min, double max, int depth, double free, double turn)
        {
            Name = name; Tier = tier; Width = width; Height = height; ArrowCount = arrows;
            StageADensity = stageA; TargetDensity = target; MinDensity = min; MaxDensity = max;
            TargetDepth = depth; TargetFreeRatio = free; TurnProbability = turn;
        }

        // The first four are the tier defaults, in DifficultyTier order. The rest are experimental and stay out of the campaign.
        public static LevelGenerationProfile[] CreatePresets() => new[]
        {
            new LevelGenerationProfile("Dễ 6x6", DifficultyTier.Easy, 6, 6, 6, .55, .55, .45, .65, 2, .65, .20),
            new LevelGenerationProfile("Thường 9x9", DifficultyTier.Normal, 9, 9, 13, .72, .72, .60, .80, 5, .40, .40),
            new LevelGenerationProfile("Khó 13x13", DifficultyTier.Hard, 13, 13, 25, .60, .80, .75, .88, 8, .23, .65),
            new LevelGenerationProfile("Siêu khó 16x16", DifficultyTier.SuperHard, 16, 16, 35, .62, .88, .83, .92, 11, .17, .65),
            Large("Lớn 20x20", 20, 20, 55),
            Large("Lớn vuông 24x24", 24, 24, 80),
            Large("Lớn dọc 20x28", 20, 28, 80),
            Large("Lớn nhất 24x32", 24, 32, 100),
            Large("Large Square 32x32", 32, 32, 120),
            Large("Extra Large Portrait 32x48", 32, 48, 160),
            Large("Giant Square 40x40", 40, 40, 180),
            // Leave more free cells for the last heads. Tail extension still targets 87%.
            Large("Giant Portrait 40x60", 40, 60, 250, .35),
        };

        private static LevelGenerationProfile Large(string name, int width, int height, int arrows, double stageA = .45) =>
            new(name + " (thử nghiệm)", DifficultyTier.SuperHard, width, height, arrows, stageA, .87, .83, .92, 12, .20, .70);
    }

    [Serializable]
    public sealed class LevelGenerationSettings
    {
        // Limits of this tool only. Runtime and LevelValidator accept other sizes.
        public const int MinSide = 4, MaxWidth = 40, MaxHeight = 60, MaxCells = 2400, MaxArrows = 300, MinLength = 2, MaxLength = 128;

        public LevelGenerationProfile Profile;
        public DifficultyTier Tier;
        public int Width, Height;
        public int ArrowCount;
        // 0 asks for exactly ArrowCount. Otherwise each board draws its count from ArrowCount to ArrowCountMax.
        public int ArrowCountMax;
        public int LevelCount = 1;
        public int Seed = 1;
        // 0 means ten attempts for each requested level.
        public int MaxAttempts;
        public double TimeLimitSeconds = 60;
        public int MaxArrowLength = MaxLength;
        public int CandidatesPerArrow = 48;
        public bool ChallengeMode;
        public bool VisualDiversity;
        public bool ChallengeActive => ChallengeMode && (Tier == DifficultyTier.Hard || Tier == DifficultyTier.SuperHard);
        // Cells that arrows may use. Null allows all. Exit rays still cross the other cells, up to the board edge.
        public Func<Vector2Int, bool> IsCellAllowed;
        public ShapePreset Shape;
        public bool FullShape;
        public bool Full => FullShape || Shape != ShapePreset.Rectangle;

        public void SetShape(ShapePreset shape)
        {
            Shape = shape;
            FullShape = shape != ShapePreset.Rectangle;
            if (FullShape && !LevelShape.Supported(Width, Height)) Width = Height = 16;
            BindMask();
        }

        // Delegates do not survive a Unity domain reload.
        public void BindMask() => IsCellAllowed = Shape == ShapePreset.Rectangle ? null : p => Shape.Active(p, Width);

        public LevelGenerationSettings(LevelGenerationProfile profile)
        {
            Profile = profile;
            Tier = profile.Tier;
            Width = profile.Width;
            Height = profile.Height;
            ArrowCount = profile.ArrowCount;
        }

        public int AttemptLimit => MaxAttempts > 0 ? MaxAttempts : (int)Math.Min(int.MaxValue, LevelCount * 10L);
        public int HighestArrowCount => ArrowCountMax > 0 ? ArrowCountMax : ArrowCount;

        public int CountAllowedCells()
        {
            if (IsCellAllowed == null) return Width * Height;
            int count = 0;
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    if (IsCellAllowed(new Vector2Int(x, y))) count++;
            return count;
        }

        // Null when the request can be tried. It may still fall short. Comparisons are written so that NaN fails.
        public string Validate()
        {
            if (Profile == null) return "Chưa chọn mẫu có sẵn.";
            if (Width < MinSide || Width > MaxWidth || Height < MinSide || Height > MaxHeight || Width * Height > MaxCells)
                return $"Lưới {Width}x{Height} nằm ngoài giới hạn, cần từ {MinSide}x{MinSide} đến {MaxWidth}x{MaxHeight}.";
            if (ArrowCount < 1 || HighestArrowCount > MaxArrows) return $"Số mũi tên phải từ 1 đến {MaxArrows}.";
            if (HighestArrowCount < ArrowCount) return "Số mũi tên tối đa đang nhỏ hơn số tối thiểu.";
            if (LevelCount < 1) return "Cần sinh ít nhất một level.";
            if (MaxAttempts < 0) return "Số lần thử tối đa không được âm.";
            if (!(TimeLimitSeconds > 0)) return "Giới hạn thời gian phải lớn hơn 0.";
            if (CandidatesPerArrow < 1) return "Cần ít nhất một phương án thử cho mỗi mũi tên.";
            if (MaxArrowLength < MinLength || MaxArrowLength > MaxLength)
                return $"Độ dài tối đa của mũi tên phải từ {MinLength} đến {MaxLength} ô.";
            var p = Profile;
            if (!(p.StageADensity > 0 && p.StageADensity <= p.TargetDensity && p.TargetDensity <= 1))
                return "Mật độ của mẫu không hợp lệ, cần 0 < giai đoạn A <= mục tiêu <= 100%.";
            if (!(p.MinDensity >= 0 && p.MinDensity <= p.MaxDensity && p.MaxDensity <= 1))
                return "Khoảng mật độ cho phép của mẫu không hợp lệ.";
            if (p.TargetDepth < 1 || !(p.TargetFreeRatio >= 0 && p.TargetFreeRatio <= 1) || !(p.TurnProbability >= 0 && p.TurnProbability <= 1))
                return "Độ sâu, tỷ lệ mở đầu hoặc xác suất rẽ của mẫu không hợp lệ.";

            int cells = CountAllowedCells();
            if (Full)
            {
                if (Shape != ShapePreset.Rectangle && !LevelShape.Supported(Width, Height))
                    return "Hình đặc biệt cần lưới 16×16, 24×24 hoặc 32×32.";
                if (cells != Shape.Cells(new Vector2Int(Width, Height))) return "Số ô không đúng với hình đã chọn.";
                if (IsCellAllowed != null)
                    for (int y = 0; y < Height; y++)
                        for (int x = 0; x < Width; x++)
                        {
                            var point = new Vector2Int(x, y);
                            if (IsCellAllowed(point) != Shape.Active(point, Width)) return "Mask không khớp với hình đã chọn.";
                        }
                if (HighestArrowCount != ArrowCount) return "Full Shape cần số mũi tên cố định.";
                if (2 * ArrowCount > cells || ArrowCount * MaxArrowLength < cells)
                    return $"Với {cells} ô, cần từ {(cells + MaxArrowLength - 1) / MaxArrowLength} đến {cells / 2} mũi tên.";
                return null;
            }
            int stageA = LevelGenerator.Budget(p.StageADensity, cells), final = LevelGenerator.Budget(p.TargetDensity, cells);
            if (MinLength * HighestArrowCount > stageA)
                return $"Quá nhiều mũi tên cho lưới này. Tối đa {stageA / MinLength} mũi tên, hoặc hãy tăng kích thước lưới.";
            if (final < p.MinDensity * cells || final > p.MaxDensity * cells)
                return $"Lưới quá nhỏ: mục tiêu {final} ô nằm ngoài khoảng mật độ cho phép. Hãy tăng kích thước lưới.";
            if ((long)ArrowCount * MaxArrowLength < p.MinDensity * cells)
                return $"Quá ít mũi tên để lấp {p.MinDensity:P0} lưới. Hãy tăng số mũi tên hoặc độ dài tối đa ({MaxArrowLength} ô).";
            return null;
        }
    }
}
