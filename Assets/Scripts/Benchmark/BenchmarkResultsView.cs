using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// The results panel (UI Toolkit: Assets/UI/Benchmark/BenchmarkResults.uxml + .uss).
// Created only after the last scene has been measured and unloaded, so it never costs anything during a run.
public static class BenchmarkResultsView
{
    private static readonly string[] COLUMNS =
    {
        "Run", "Scene", "Status", "Avg FPS", "1% low FPS", "Median ms", "p95 ms", "p99 ms",
        "CPU main ms", "CPU render ms", "GPU ms", "Bound", "Peak mem MB", "Load ms"
    };

    public static GameObject Show(PanelSettings panelSettings, VisualTreeAsset layout, BenchmarkEnvironment env,
                                  List<BenchmarkSceneResult> results, string folder, Action runAgain)
    {
        if (panelSettings == null || layout == null)
        {
            Debug.LogWarning("[Benchmark] No results panel: Results Panel Settings or Results Layout is not assigned on the runner. Results are in " + folder);
            return null;
        }

        var view = new GameObject("Benchmark Results");
        view.SetActive(false);

        // The parent scene has no camera; once the last scene unloads nothing clears the screen without this one.
        var cam = view.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 0;

        var document = view.AddComponent<UIDocument>();
        document.panelSettings = panelSettings;
        document.visualTreeAsset = layout;
        view.SetActive(true);

        VisualElement root = document.rootVisualElement;
        root.Q<Label>("summaryLabel").text = env.OneLine;
        root.Q<Label>("pathLabel").text = "Results saved to " + folder;
        root.Q<Button>("runAgainButton").clicked += runAgain;

        var warnings = new List<string>(env.Warnings);
        foreach (BenchmarkSceneResult r in results)
        {
            warnings.AddRange(BenchmarkReport.ResultWarnings(r));
        }
        Label warningsLabel = root.Q<Label>("warningsLabel");
        warningsLabel.text = string.Join("\n", warnings);
        warningsLabel.EnableInClassList("hidden", warnings.Count == 0);

        VisualElement rows = root.Q<VisualElement>("rowsContainer");
        rows.Add(MakeRow(COLUMNS, "results-row--header"));
        for (int i = 0; i < results.Count; i++)
        {
            VisualElement row = MakeRow(Cells(results[i]), i % 2 == 1 ? "results-row--alt" : null);
            row.EnableInClassList("results-row--skipped", !results[i].Measured);
            rows.Add(row);
        }
        return view;
    }

    private static string[] Cells(BenchmarkSceneResult r)
    {
        if (!r.Measured)
        {
            var cells = new string[COLUMNS.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = "-";
            }
            cells[0] = r.Run.ToString();
            cells[1] = r.Label;
            cells[2] = $"{r.Status}: {r.Note}";
            return cells;
        }

        BenchmarkStat frame = r.Stats[BenchmarkChannels.FRAME];
        double peakMemory = r.Stats[BenchmarkChannels.TOTAL_MEMORY].Max;
        if (double.IsNaN(peakMemory))
        {
            peakMemory = r.Stats[BenchmarkChannels.SYSTEM_MEMORY].Max;
        }

        return new[]
        {
            r.Run.ToString(),
            r.Label,
            r.Status,
            BenchmarkReport.Ui(r.AvgFps, 1),
            BenchmarkReport.Ui(r.OnePercentLowFps, 1),
            BenchmarkReport.Ui(frame.Median, 2),
            BenchmarkReport.Ui(frame.P95, 2),
            BenchmarkReport.Ui(frame.P99, 2),
            BenchmarkReport.Ui(r.Stats[BenchmarkChannels.CPU_MAIN].Median, 2),
            BenchmarkReport.Ui(r.Stats[BenchmarkChannels.CPU_RENDER].Median, 2),
            BenchmarkReport.GpuCell(r),
            BenchmarkReport.BoundCell(r),
            BenchmarkReport.Ui(peakMemory, 0),
            BenchmarkReport.Ui(r.LoadMs, 0)
        };
    }

    private static VisualElement MakeRow(string[] cells, string extraClass)
    {
        var row = new VisualElement();
        row.AddToClassList("results-row");
        if (extraClass != null)
        {
            row.AddToClassList(extraClass);
        }
        for (int i = 0; i < cells.Length; i++)
        {
            var cell = new Label(cells[i]);
            cell.AddToClassList("results-cell");
            if (i == 1)
            {
                cell.AddToClassList("results-cell--name");
            }
            else if (i == 2)
            {
                cell.AddToClassList("results-cell--status");
            }
            row.Add(cell);
        }
        return row;
    }
}
