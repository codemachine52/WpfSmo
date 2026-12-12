using System;

namespace SimplexMethodApp.Models
{
    public enum ConstraintSign
    {
        LessOrEqual,    // <=
        GreaterOrEqual, // >=
        Equal           // =
    }

    public class SimplexProblem
    {
        public int VariablesCount { get; set; }
        public int ConstraintsCount { get; set; }
        public bool IsMaximize { get; set; } = true;
        public bool RequireInteger { get; set; } = false;
        public double[] Objective { get; set; }
        public double[,] Matrix { get; set; }
        public ConstraintSign[] Signs { get; set; }
        public double[] Rhs { get; set; }

        public static SimplexProblem CreateDefaultVariant4()
        {
            return new SimplexProblem
            {
                VariablesCount = 3,
                ConstraintsCount = 4,
                IsMaximize = true,
                RequireInteger = false,
                Objective = new double[] { 3, 5, 4 },
                Matrix = new double[,]
                {
                    { 0, 4, 6 },
                    { 2, 3, 1 },
                    { 3, 1, 0 },
                    { 1, 0, 1 }
                },
                Signs = new[]
                {
                    ConstraintSign.LessOrEqual,
                    ConstraintSign.LessOrEqual,
                    ConstraintSign.LessOrEqual,
                    ConstraintSign.LessOrEqual
                },
                Rhs = new double[] { 240, 180, 200, 160 }
            };
        }

        public static SimplexProblem CreateEmpty(int varsCount, int consCount, bool isMax, bool requireInteger = false)
        {
            var signs = new ConstraintSign[consCount];
            for (int i = 0; i < consCount; i++)
                signs[i] = ConstraintSign.LessOrEqual;

            return new SimplexProblem
            {
                VariablesCount = varsCount,
                ConstraintsCount = consCount,
                IsMaximize = isMax,
                RequireInteger = requireInteger,
                Objective = new double[varsCount],
                Matrix = new double[consCount, varsCount],
                Signs = signs,
                Rhs = new double[consCount]
            };
        }

        public SimplexProblem CloneWithExtraConstraint(int varIndex, ConstraintSign sign, double rhsValue)
        {
            int m = ConstraintsCount;
            int n = VariablesCount;

            var newMatrix = new double[m + 1, n];
            var newSigns = new ConstraintSign[m + 1];
            var newRhs = new double[m + 1];

            for (int i = 0; i < m; i++)
            {
                newSigns[i] = Signs[i];
                newRhs[i] = Rhs[i];
                for (int j = 0; j < n; j++) newMatrix[i, j] = Matrix[i, j];
            }

            newMatrix[m, varIndex] = 1.0;
            newSigns[m] = sign;
            newRhs[m] = rhsValue;

            return new SimplexProblem
            {
                VariablesCount = n,
                ConstraintsCount = m + 1,
                IsMaximize = IsMaximize,
                RequireInteger = RequireInteger,
                Objective = (double[])Objective.Clone(),
                Matrix = newMatrix,
                Signs = newSigns,
                Rhs = newRhs
            };
        }

        public static string SignToString(ConstraintSign sign)
        {
            switch (sign)
            {
                case ConstraintSign.GreaterOrEqual: return ">=";
                case ConstraintSign.Equal: return "=";
                default: return "<=";
            }
        }

        public static string SignToDisplay(ConstraintSign sign)
        {
            switch (sign)
            {
                case ConstraintSign.GreaterOrEqual: return "≥";
                case ConstraintSign.Equal: return "=";
                default: return "≤";
            }
        }

        public static ConstraintSign ParseSign(string text)
        {
            string s = (text ?? string.Empty).Trim();
            if (s == ">=" || s == "≥") return ConstraintSign.GreaterOrEqual;
            if (s == "=" || s == "==") return ConstraintSign.Equal;
            return ConstraintSign.LessOrEqual;
        }
    }
}
