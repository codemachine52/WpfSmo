using System;
using System.Collections.Generic;

namespace SimplexMethodApp.Models
{
    public enum SimplexStatus
    {
        Optimal,
        Infeasible,
        Unbounded
    }

    public class SimplexStep
    {
        public string Title { get; set; }
        public string[] ColumnNames { get; set; }
        public string[] RowBasisNames { get; set; }
        public double[,] Tableau { get; set; }
        public int PivotRow { get; set; } = -1;
        public int PivotCol { get; set; } = -1;
    }

    public class SimplexResult
    {
        public SimplexStatus Status { get; set; }
        public double[] Solution { get; set; }
        public double ObjectiveValue { get; set; }
        public int Iterations { get; set; }
        public string Message { get; set; }
        public List<SimplexStep> Steps { get; set; } = new List<SimplexStep>();
    }

    internal static class SimplexSolver
    {
        private const double Eps = 1e-9;

        private struct ExtraCol
        {
            public int Row;
            public double Coeff;
            public bool IsArtificial;
        }

        private class BbNode
        {
            public SimplexProblem Problem;
            public double Bound;
            public double[] Solution;
        }

        public static SimplexResult Solve(SimplexProblem problem)
        {
            if (problem.RequireInteger)
                return SolveIntegerBranchAndBound(problem);

            return SolveContinuous(problem, recordSteps: true);
        }

        private static SimplexResult SolveIntegerBranchAndBound(SimplexProblem rootProblem)
        {
            var rootRes = SolveContinuous(rootProblem, recordSteps: true);
            if (rootRes.Status != SimplexStatus.Optimal)
                return rootRes;

            double rootObj = rootRes.ObjectiveValue;
            int fracIdx = FindMostFractionalVariable(rootRes.Solution);
            string optType = rootProblem.IsMaximize ? "Максимум" : "Минимум";

            if (fracIdx == -1)
            {
                var exactInt = RoundSolution(rootRes.Solution);
                double exactObj = CalcObjective(rootProblem.Objective, exactInt);
                rootRes.Solution = exactInt;
                rootRes.ObjectiveValue = exactObj;
                rootRes.Message = $"Оптимальное целочисленное решение найдено сразу на корневом шаге ({optType}). Итераций симплекса: {rootRes.Iterations}.";
                return rootRes;
            }

            bool isMax = rootProblem.IsMaximize;
            double bestObj = isMax ? double.NegativeInfinity : double.PositiveInfinity;
            double[] bestSol = null;

            var openNodes = new List<BbNode>
            {
                new BbNode
                {
                    Problem = rootProblem,
                    Bound = rootObj,
                    Solution = rootRes.Solution
                }
            };

            int nodesEvaluated = 1;
            const int maxNodes = 3000;

            while (openNodes.Count > 0 && nodesEvaluated < maxNodes)
            {
                // Выбираем узел с наилучшей оценкой (Best-First Search)
                int bestNodeIdx = 0;
                for (int i = 1; i < openNodes.Count; i++)
                {
                    if (isMax ? (openNodes[i].Bound > openNodes[bestNodeIdx].Bound) : (openNodes[i].Bound < openNodes[bestNodeIdx].Bound))
                        bestNodeIdx = i;
                }

                var node = openNodes[bestNodeIdx];
                openNodes.RemoveAt(bestNodeIdx);

                if (isMax && node.Bound <= bestObj + 1e-7) continue;
                if (!isMax && node.Bound >= bestObj - 1e-7) continue;

                int jFrac = FindMostFractionalVariable(node.Solution);
                if (jFrac == -1)
                {
                    var cand = RoundSolution(node.Solution);
                    double candObj = CalcObjective(rootProblem.Objective, cand);
                    if ((isMax && candObj > bestObj + 1e-7) || (!isMax && candObj < bestObj - 1e-7))
                    {
                        bestObj = candObj;
                        bestSol = cand;
                    }
                    continue;
                }

                double val = node.Solution[jFrac];
                double floorVal = Math.Floor(val);
                double ceilVal = Math.Ceiling(val);

                var children = new[]
                {
                    node.Problem.CloneWithExtraConstraint(jFrac, ConstraintSign.LessOrEqual, floorVal),
                    node.Problem.CloneWithExtraConstraint(jFrac, ConstraintSign.GreaterOrEqual, ceilVal)
                };

                foreach (var childProb in children)
                {
                    nodesEvaluated++;
                    var childRes = SolveContinuous(childProb, recordSteps: false);
                    if (childRes.Status != SimplexStatus.Optimal) continue;

                    if (isMax && childRes.ObjectiveValue <= bestObj + 1e-7) continue;
                    if (!isMax && childRes.ObjectiveValue >= bestObj - 1e-7) continue;

                    if (FindMostFractionalVariable(childRes.Solution) == -1)
                    {
                        var cand = RoundSolution(childRes.Solution);
                        double candObj = CalcObjective(rootProblem.Objective, cand);
                        if ((isMax && candObj > bestObj + 1e-7) || (!isMax && candObj < bestObj - 1e-7))
                        {
                            bestObj = candObj;
                            bestSol = cand;
                        }
                    }
                    else
                    {
                        openNodes.Add(new BbNode
                        {
                            Problem = childProb,
                            Bound = childRes.ObjectiveValue,
                            Solution = childRes.Solution
                        });
                    }
                }
            }

            if (bestSol == null)
            {
                return new SimplexResult
                {
                    Status = SimplexStatus.Infeasible,
                    Iterations = rootRes.Iterations,
                    Message = $"Целочисленных допустимых решений не найдено (проверено узлов ветвления: {nodesEvaluated}).",
                    Steps = rootRes.Steps
                };
            }

            string limitNote = nodesEvaluated >= maxNodes ? " (достигнут лимит узлов)" : "";
            return new SimplexResult
            {
                Status = SimplexStatus.Optimal,
                Solution = bestSol,
                ObjectiveValue = bestObj,
                Iterations = rootRes.Iterations,
                Message = $"Оптимальное целочисленное решение найдено ({optType}). Непрерывный оптимум: {rootObj:0.####}, узлов ветвлений: {nodesEvaluated}{limitNote}.",
                Steps = rootRes.Steps
            };
        }

        private static int FindMostFractionalVariable(double[] x)
        {
            int bestIdx = -1;
            double bestScore = -1.0;
            for (int j = 0; j < x.Length; j++)
            {
                double frac = Math.Abs(x[j] - Math.Round(x[j]));
                if (frac > 1e-6)
                {
                    double score = 0.5 - Math.Abs(frac - 0.5);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestIdx = j;
                    }
                }
            }
            return bestIdx;
        }

        private static double[] RoundSolution(double[] x)
        {
            var res = new double[x.Length];
            for (int j = 0; j < x.Length; j++) res[j] = Math.Round(x[j]);
            return res;
        }

        private static double CalcObjective(double[] c, double[] x)
        {
            double sum = 0;
            for (int j = 0; j < c.Length; j++) sum += c[j] * x[j];
            return sum;
        }

        private static SimplexResult SolveContinuous(SimplexProblem problem, bool recordSteps)
        {
            int m = problem.ConstraintsCount;
            int n = problem.VariablesCount;

            var A = new double[m, n];
            var b = new double[m];
            var signs = new ConstraintSign[m];
            var c = new double[n];

            for (int j = 0; j < n; j++) c[j] = problem.Objective[j];
            for (int i = 0; i < m; i++)
            {
                b[i] = problem.Rhs[i];
                signs[i] = problem.Signs[i];
                for (int j = 0; j < n; j++) A[i, j] = problem.Matrix[i, j];
            }

            // Шаг 1: Приводим все правые части к b[i] >= 0
            for (int i = 0; i < m; i++)
            {
                if (b[i] < -Eps)
                {
                    b[i] = -b[i];
                    for (int j = 0; j < n; j++) A[i, j] = -A[i, j];
                    if (signs[i] == ConstraintSign.LessOrEqual) signs[i] = ConstraintSign.GreaterOrEqual;
                    else if (signs[i] == ConstraintSign.GreaterOrEqual) signs[i] = ConstraintSign.LessOrEqual;
                }
            }

            // Шаг 2: Формируем балансовые (s) и искусственные (a) переменные
            var colNames = new List<string>();
            for (int j = 0; j < n; j++) colNames.Add($"x{j + 1}");

            var extraCols = new List<ExtraCol>();
            var basis = new int[m];
            for (int i = 0; i < m; i++) basis[i] = -1;

            int slackCount = 0;
            for (int i = 0; i < m; i++)
            {
                if (signs[i] == ConstraintSign.LessOrEqual)
                {
                    slackCount++;
                    int colId = n + extraCols.Count;
                    extraCols.Add(new ExtraCol { Row = i, Coeff = 1.0, IsArtificial = false });
                    colNames.Add($"s{slackCount}");
                    basis[i] = colId;
                }
                else if (signs[i] == ConstraintSign.GreaterOrEqual)
                {
                    slackCount++;
                    extraCols.Add(new ExtraCol { Row = i, Coeff = -1.0, IsArtificial = false });
                    colNames.Add($"s{slackCount}");
                }
            }

            var artCols = new List<int>();
            int artCount = 0;
            for (int i = 0; i < m; i++)
            {
                if (signs[i] == ConstraintSign.GreaterOrEqual || signs[i] == ConstraintSign.Equal)
                {
                    artCount++;
                    int colId = n + extraCols.Count;
                    extraCols.Add(new ExtraCol { Row = i, Coeff = 1.0, IsArtificial = true });
                    colNames.Add($"a{artCount}");
                    basis[i] = colId;
                    artCols.Add(colId);
                }
            }

            int totalVars = n + extraCols.Count;
            var T = new double[m + 1, totalVars + 1];
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++) T[i, j] = A[i, j];
                T[i, totalVars] = b[i];
            }
            for (int k = 0; k < extraCols.Count; k++)
            {
                T[extraCols[k].Row, n + k] = extraCols[k].Coeff;
            }

            var steps = recordSteps ? new List<SimplexStep>() : null;
            int totalIters = 0;

            // Фаза 1 (если есть искусственные переменные)
            if (artCols.Count > 0)
            {
                for (int j = 0; j <= totalVars; j++) T[m, j] = 0;
                foreach (int ac in artCols) T[m, ac] = 1.0;

                for (int i = 0; i < m; i++)
                {
                    if (artCols.Contains(basis[i]))
                    {
                        for (int j = 0; j <= totalVars; j++)
                            T[m, j] -= T[i, j];
                    }
                }
                CleanZeros(T);

                int phase1Iters;
                RunSimplex(T, basis, m, totalVars, colNames, "Фаза 1", steps, out phase1Iters);
                totalIters += phase1Iters;

                if (Math.Abs(T[m, totalVars]) > 1e-6)
                {
                    return new SimplexResult
                    {
                        Status = SimplexStatus.Infeasible,
                        Iterations = totalIters,
                        Message = "Система ограничений несовместна: допустимых решений не существует.",
                        Steps = steps ?? new List<SimplexStep>()
                    };
                }

                // Выводим оставшиеся искусственные переменные из базиса
                int numRealVars = totalVars - artCols.Count;
                for (int i = 0; i < m; i++)
                {
                    if (basis[i] >= numRealVars)
                    {
                        int pivCol = -1;
                        for (int j = 0; j < numRealVars; j++)
                        {
                            if (Math.Abs(T[i, j]) > 1e-7) { pivCol = j; break; }
                        }
                        if (pivCol != -1)
                        {
                            Pivot(T, basis, i, pivCol);
                        }
                    }
                }

                // Удаляем столбцы искусственных переменных и вырожденные нулевые строки
                var keepRows = new List<int>();
                for (int i = 0; i < m; i++)
                {
                    if (basis[i] < numRealVars) keepRows.Add(i);
                }

                int newM = keepRows.Count;
                var newT = new double[newM + 1, numRealVars + 1];
                var newBasis = new int[newM];
                for (int r = 0; r < newM; r++)
                {
                    int oldR = keepRows[r];
                    newBasis[r] = basis[oldR];
                    for (int j = 0; j < numRealVars; j++) newT[r, j] = T[oldR, j];
                    newT[r, numRealVars] = T[oldR, totalVars];
                }

                T = newT;
                basis = newBasis;
                m = newM;
                totalVars = numRealVars;
                colNames = colNames.GetRange(0, numRealVars);
            }

            // Фаза 2: Основная целевая функция
            for (int j = 0; j <= totalVars; j++) T[m, j] = 0;
            double objSign = problem.IsMaximize ? -1.0 : 1.0;
            for (int j = 0; j < n; j++) T[m, j] = objSign * c[j];

            for (int i = 0; i < m; i++)
            {
                int bCol = basis[i];
                double factor = T[m, bCol];
                if (Math.Abs(factor) > 1e-12)
                {
                    for (int j = 0; j <= totalVars; j++)
                        T[m, j] -= factor * T[i, j];
                }
            }
            CleanZeros(T);

            int phase2Iters;
            string phasePrefix = artCols.Count > 0 ? "Фаза 2" : "Симплекс";
            SimplexStatus status = RunSimplex(T, basis, m, totalVars, colNames, phasePrefix, steps, out phase2Iters);
            totalIters += phase2Iters;

            if (status == SimplexStatus.Unbounded)
            {
                return new SimplexResult
                {
                    Status = SimplexStatus.Unbounded,
                    Iterations = totalIters,
                    Message = "Целевая функция не ограничена в области допустимых решений (оптимума не существует).",
                    Steps = steps ?? new List<SimplexStep>()
                };
            }

            var x = new double[n];
            for (int i = 0; i < m; i++)
            {
                if (basis[i] >= 0 && basis[i] < n)
                {
                    x[basis[i]] = Math.Max(0.0, T[i, totalVars]);
                }
            }

            double objVal = CalcObjective(c, x);
            string optType = problem.IsMaximize ? "Максимум" : "Минимум";

            return new SimplexResult
            {
                Status = SimplexStatus.Optimal,
                Solution = x,
                ObjectiveValue = objVal,
                Iterations = totalIters,
                Message = $"Оптимальное решение найдено ({optType}). Итераций: {totalIters}.",
                Steps = steps ?? new List<SimplexStep>()
            };
        }

        private static SimplexStatus RunSimplex(
            double[,] T, int[] basis, int m, int numVars, List<string> colNames,
            string phaseTitle, List<SimplexStep> steps, out int iterations)
        {
            iterations = 0;
            const int maxIter = 500;

            while (iterations < maxIter)
            {
                int enterCol = -1;
                if (iterations < 50)
                {
                    double minVal = -1e-7;
                    for (int j = 0; j < numVars; j++)
                    {
                        if (T[m, j] < minVal)
                        {
                            minVal = T[m, j];
                            enterCol = j;
                        }
                    }
                }
                else
                {
                    for (int j = 0; j < numVars; j++)
                    {
                        if (T[m, j] < -1e-7)
                        {
                            enterCol = j;
                            break;
                        }
                    }
                }

                if (enterCol == -1)
                {
                    if (steps != null)
                        steps.Add(CreateSnapshot($"{phaseTitle} — итоговая таблица (итерация {iterations})", T, basis, m, numVars, colNames, -1, -1));
                    return SimplexStatus.Optimal;
                }

                int leaveRow = -1;
                double minRatio = double.MaxValue;
                for (int i = 0; i < m; i++)
                {
                    double aij = T[i, enterCol];
                    if (aij > 1e-9)
                    {
                        double ratio = T[i, numVars] / aij;
                        if (ratio < minRatio - 1e-11)
                        {
                            minRatio = ratio;
                            leaveRow = i;
                        }
                        else if (Math.Abs(ratio - minRatio) <= 1e-11 && leaveRow != -1)
                        {
                            if (basis[i] < basis[leaveRow]) leaveRow = i;
                        }
                    }
                }

                if (leaveRow == -1)
                {
                    if (steps != null)
                        steps.Add(CreateSnapshot($"{phaseTitle} — итерация {iterations} (не ограничена)", T, basis, m, numVars, colNames, -1, enterCol));
                    return SimplexStatus.Unbounded;
                }

                if (steps != null && steps.Count < 30)
                {
                    string stepTitle = iterations == 0
                        ? $"{phaseTitle} — начальная таблица (ввод {colNames[enterCol]}, вывод {colNames[basis[leaveRow]]})"
                        : $"{phaseTitle} — итерация {iterations} (ввод {colNames[enterCol]}, вывод {colNames[basis[leaveRow]]})";
                    steps.Add(CreateSnapshot(stepTitle, T, basis, m, numVars, colNames, leaveRow, enterCol));
                }

                Pivot(T, basis, leaveRow, enterCol);
                iterations++;
            }

            return SimplexStatus.Optimal;
        }

        private static SimplexStep CreateSnapshot(
            string title, double[,] T, int[] basis, int m, int numVars, List<string> colNames, int pivRow, int pivCol)
        {
            var cols = new string[numVars + 1];
            for (int j = 0; j < numVars; j++) cols[j] = colNames[j];
            cols[numVars] = "Своб. чл.";

            var rows = new string[m + 1];
            for (int i = 0; i < m; i++)
                rows[i] = (basis[i] >= 0 && basis[i] < colNames.Count) ? colNames[basis[i]] : "?";
            rows[m] = "F";

            var copy = (double[,])T.Clone();

            return new SimplexStep
            {
                Title = title,
                ColumnNames = cols,
                RowBasisNames = rows,
                Tableau = copy,
                PivotRow = pivRow,
                PivotCol = pivCol
            };
        }

        private static void Pivot(double[,] T, int[] basis, int pRow, int pCol)
        {
            int rows = T.GetLength(0);
            int cols = T.GetLength(1);
            double piv = T[pRow, pCol];

            for (int j = 0; j < cols; j++) T[pRow, j] /= piv;

            for (int i = 0; i < rows; i++)
            {
                if (i == pRow) continue;
                double factor = T[i, pCol];
                if (Math.Abs(factor) > 0)
                {
                    for (int j = 0; j < cols; j++)
                        T[i, j] -= factor * T[pRow, j];
                }
            }

            CleanZeros(T);
            basis[pRow] = pCol;
        }

        private static void CleanZeros(double[,] T)
        {
            int rows = T.GetLength(0);
            int cols = T.GetLength(1);
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                    if (Math.Abs(T[i, j]) < 1e-12) T[i, j] = 0.0;
        }
    }
}
