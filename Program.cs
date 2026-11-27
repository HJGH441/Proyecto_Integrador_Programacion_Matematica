using System;
using System.Collections.Generic;
using Google.OrTools.LinearSolver;
using ScottPlot;

class Program
{
    static void Main()
    {
        // 1. Crear Solver
        Solver solver = Solver.CreateSolver("SCIP");
        if (solver == null)
        {
            Console.WriteLine("No se pudo inicializar SCIP.");
            return;
        }
        // 2. Variables de decisión
        // X1: observaciones para entrenamiento
        // X2: observaciones para calibración
        Variable X1 = solver.MakeIntVar(800, double.PositiveInfinity, "X1");
        Variable X2 = solver.MakeIntVar(300, double.PositiveInfinity, "X2");
        // 3. Restricción de observaciones disponibles
        Constraint totalDatos = solver.MakeConstraint(
            double.NegativeInfinity, 1600, "MaxDatos");

        totalDatos.SetCoefficient(X1, 1);
        totalDatos.SetCoefficient(X2, 1);

        // 4. Función objetivo
        Objective objective = solver.Objective();

        objective.SetCoefficient(X1, 0.06);
        objective.SetCoefficient(X2, 0.04);

        objective.SetMaximization();

        // 5. Resolver
        Solver.ResultStatus resultStatus = solver.Solve();

        if (resultStatus != Solver.ResultStatus.OPTIMAL &&
            resultStatus != Solver.ResultStatus.FEASIBLE)
        {
            Console.WriteLine("No se encontró solución factible.");
            return;
        }

        // 6. Obtener solución
        int entrenamiento = (int)Math.Round(X1.SolutionValue());
        int calibracion = (int)Math.Round(X2.SolutionValue());

        // Las observaciones restantes se destinan a prueba
        int prueba = 2000 - entrenamiento - calibracion;

        Console.WriteLine("Solución encontrada:");
        Console.WriteLine($"Entrenamiento (X1): {entrenamiento}");
        Console.WriteLine($"Calibración (X2): {calibracion}");
        Console.WriteLine($"Prueba (X3): {prueba}");
        Console.WriteLine($"Utilidad máxima: {objective.Value():F2}");

        // 7. Definir las rectas de las restricciones
        // Cada recta tiene la forma A*X1 + B*X2 = C

        var rectas = new List<(
            string Nombre,
            double A,
            double B,
            double C,
            ScottPlot.Color Color)>
        {
            ("Datos disponibles: X1 + X2 = 1600",
                1, 1, 1600, Colors.Blue),

            ("Entrenamiento mínimo: X1 = 800",
                1, 0, 800, Colors.Purple),

            ("Calibración mínima: X2 = 300",
                0, 1, 300, Colors.Green)
        };

        // 8. Límites de la gráfica
        double xMin = 700;
        double xMax = 1400;
        double yMin = 200;
        double yMax = 900;

        // 9. Crear gráfica
        var plt = new ScottPlot.Plot();

        // 9.1. Construir los vértices de la región factible
        ScottPlot.Coordinates[] verticesRegion =
        {
            new(800, 300),
            new(1300, 300),
            new(800, 800)
        };

        // 9.2. Dibujar y sombrear la región factible
        var regionFactible = plt.Add.Polygon(verticesRegion);

        regionFactible.FillColor = Colors.LightBlue.WithAlpha(0.35);
        regionFactible.LineColor = Colors.LightBlue;
        regionFactible.LineWidth = 2;
        regionFactible.LegendText = "Región factible";

        // 9.3. Dibujar las fronteras de las restricciones
        foreach (var r in rectas)
        {
            ScottPlot.Plottables.LinePlot linea;

            if (Math.Abs(r.B) < 1e-9)
            {
                // Recta vertical: X1 = C / A
                double x = r.C / r.A;
                linea = plt.Add.Line(x, yMin, x, yMax);
            }
            else
            {
                // Recta normal: X2 = (C - A*X1) / B
                double y1 = (r.C - r.A * xMin) / r.B;
                double y2 = (r.C - r.A * xMax) / r.B;

                linea = plt.Add.Line(xMin, y1, xMax, y2);
            }

            linea.Color = r.Color;
            linea.LineWidth = 2;
            linea.LegendText = r.Nombre;
        }

        // 10. Calcular intersecciones entre cada par de rectas
        List<double> factiblesX = new List<double>();
        List<double> factiblesY = new List<double>();

        List<double> otrosX = new List<double>();
        List<double> otrosY = new List<double>();

        Console.WriteLine("\nIntersecciones de las restricciones:");

        for (int i = 0; i < rectas.Count; i++)
        {
            for (int j = i + 1; j < rectas.Count; j++)
            {
                var r1 = rectas[i];
                var r2 = rectas[j];

                double det = r1.A * r2.B - r2.A * r1.B;

                // Rectas paralelas: no se cruzan
                if (Math.Abs(det) < 1e-9)
                    continue;

                double x = (r1.C * r2.B - r2.C * r1.B) / det;
                double y = (r1.A * r2.C - r2.A * r1.C) / det;

                // Verificar que el punto esté dentro de la gráfica
                if (x < xMin || x > xMax || y < yMin || y > yMax)
                    continue;

                // Verificar todas las restricciones
                double tol = 1e-9;

                bool factible =
                    x >= 800 - tol &&
                    y >= 300 - tol &&
                    x + y <= 1600 + tol;

                Console.WriteLine(
                    $"({x:F2}, {y:F2}) " +
                    $"[{r1.Nombre.Split(':')[0]} con {r2.Nombre.Split(':')[0]}] " +
                    $"{(factible ? "Factible" : "No factible")}");

                if (factible)
                {
                    factiblesX.Add(x);
                    factiblesY.Add(y);

                    var txt = plt.Add.Text(
                        $"({x:F0}, {y:F0})", x + 10, y + 15);

                    txt.LabelFontSize = 12;
                }
                else
                {
                    otrosX.Add(x);
                    otrosY.Add(y);
                }
            }
        }

        // 10.1. Intersecciones no factibles
        if (otrosX.Count > 0)
        {
            var otros = plt.Add.Scatter(
                otrosX.ToArray(), otrosY.ToArray());

            otros.LineWidth = 0;
            otros.MarkerSize = 8;
            otros.Color = Colors.Gray;
            otros.LegendText = "Cruce no factible";
        }

        // 10.2. Intersecciones factibles
        if (factiblesX.Count > 0)
        {
            var factibles = plt.Add.Scatter(
                factiblesX.ToArray(), factiblesY.ToArray());

            factibles.LineWidth = 0;
            factibles.MarkerSize = 12;
            factibles.Color = Colors.Black;
            factibles.LegendText = "Vértices factibles";
        }

        // 11. Dibujar la recta de utilidad máxima
        // 0.06*X1 + 0.04*X2 = utilidad máxima

        double utilidadMaxima = objective.Value();

        double yc1 = (utilidadMaxima - 0.06 * xMin) / 0.04;
        double yc2 = (utilidadMaxima - 0.06 * xMax) / 0.04;

        var lineaObjetivo = plt.Add.Line(xMin, yc1, xMax, yc2);

        lineaObjetivo.Color = Colors.Red;
        lineaObjetivo.LineWidth = 2;
        lineaObjetivo.LegendText = "Utilidad máxima";

        // 12. Marcar la solución óptima
        var optimo = plt.Add.Scatter(
            new double[] { entrenamiento },
            new double[] { calibracion });

        optimo.Color = Colors.Red;
        optimo.MarkerSize = 17;
        optimo.LineWidth = 0;
        optimo.LegendText =
            $"Solución óptima ({entrenamiento}, {calibracion})";

        // 13. Configurar gráfica
        plt.Title("Distribución óptima de observaciones");

        plt.XLabel("Observaciones de entrenamiento (X1)");
        plt.YLabel("Observaciones de calibración (X2)");

        plt.Axes.SetLimits(xMin, xMax, yMin, yMax);
        plt.ShowLegend();

        // 14. Guardar imagen
        plt.SavePng("RegionFactible.png", 1000, 750);

        Console.WriteLine("\nGráfica guardada como RegionFactible.png");
    }
}
