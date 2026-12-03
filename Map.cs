using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace DdNetProto;


public class BlockData
{
    public float X { get; set; }
    public float Y { get; set; }
    public float W { get; set; }
    public float H { get; set; }
    public int Type { get; set; }
}

public class MapData
{
    public float SpawnX { get; set; }
    public float SpawnY { get; set; }
    public float GoalX { get; set; }
    public float GoalY { get; set; }
    public float GoalW { get; set; }
    public float GoalH { get; set; }
    public List<BlockData> Blocks { get; set; } = new();
}
static partial class Program
{
    static void SaveMap(string path)
    {
        try
        {
            var map = new MapData { SpawnX = spawn.X, SpawnY = spawn.Y, GoalX = goalPos.X, GoalY = goalPos.Y, GoalW = goalSize.X, GoalH = goalSize.Y, Blocks = new List<BlockData>() };
            foreach (var b in blocks) map.Blocks.Add(new BlockData { X = b.X, Y = b.Y, W = b.W, H = b.H, Type = b.Type });
            File.WriteAllText(path, JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Console.WriteLine("Ошибка сохранения: " + ex.Message);
        }
    }

    static void LoadMapOrCreateDefault(string path)
    {
        if (!File.Exists(path))
        {
            var defaultMap = new MapData
            {
                SpawnX = 0, SpawnY = 540, GoalX = 2960, GoalY = 320, GoalW = 54, GoalH = 100,
                Blocks = new List<BlockData>
                {
                    new() { X = -2000, Y = 900, W = 9000, H = 700, Type = KILL },
                    new() { X = -300, Y = 600, W = 820, H = 90, Type = SOLID },
                    new() { X = 620, Y = 560, W = 140, H = 22, Type = SOLID },
                    new() { X = 850, Y = 500, W = 140, H = 22, Type = SOLID },
                    new() { X = 1080, Y = 440, W = 140, H = 22, Type = SOLID },
                    new() { X = 1330, Y = 200, W = 26, H = 200, Type = SOLID },
                    new() { X = 1500, Y = 380, W = 180, H = 22, Type = SOLID },
                    new() { X = 1760, Y = 460, W = 140, H = 22, Type = SOLID },
                    new() { X = 1980, Y = 540, W = 140, H = 22, Type = SOLID },
                    new() { X = 2160, Y = 320, W = 26, H = 220, Type = SOLID },
                    new() { X = 2260, Y = 380, W = 160, H = 22, Type = SOLID },
                    new() { X = 2500, Y = 300, W = 160, H = 22, Type = SOLID },
                    new() { X = 2700, Y = 420, W = 420, H = 26, Type = SOLID }
                }
            };
            try {
                File.WriteAllText(path, JsonSerializer.Serialize(defaultMap, new JsonSerializerOptions { WriteIndented = true }));
            } catch (Exception ex) { Console.WriteLine("Ошибка создания карты: " + ex.Message); }
        }

        try
        {
            var map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(path));
            if (map != null)
            {
                blocks.Clear();
                spawn = new Vector2(map.SpawnX, map.SpawnY);
                goalPos = new Vector2(map.GoalX, map.GoalY);
                goalSize = new Vector2(map.GoalW, map.GoalH);
                foreach (var b in map.Blocks ?? new List<BlockData>()) blocks.Add(new Block { X = b.X, Y = b.Y, W = b.W, H = b.H, Type = b.Type });
            }
        }
        catch (Exception ex) { Console.WriteLine("Ошибка загрузки: " + ex.Message); }
    }

    static readonly List<string> customMapPaths = new();
    static readonly string CustomMapsFolder = Path.Combine(AppContext.BaseDirectory, "CustomMaps");

    static void RefreshCustomMaps()
    {
        Directory.CreateDirectory(CustomMapsFolder);
        customMapPaths.Clear();
        customMapPaths.AddRange(Directory.GetFiles(CustomMapsFolder, "*.json")
            .OrderBy(path => File.GetCreationTimeUtc(path)));
    }

    static void SaveCustomMap()
    {
        Directory.CreateDirectory(CustomMapsFolder);
        int number = 1;
        string path;
        do { path = Path.Combine(CustomMapsFolder, $"my_map_{number:000}.json"); number++; }
        while (File.Exists(path));
        SaveMap(path);
        RefreshCustomMaps();
        Console.WriteLine($"Карта сохранена: {path}");
    }

    static void ValidateBuiltInMaps()
    {
        for (int i = 0; i < 5; i++)
        {
            string path = GetMapPath(i);
            if (!File.Exists(path)) { Console.WriteLine($"[MAP] Не найдена карта: {path}"); continue; }
            try
            {
                MapData? map = JsonSerializer.Deserialize<MapData>(File.ReadAllText(path));
                string reason = map == null ? "пустой файл карты" :
                    ValidateMap(map, out string validationReason) ? "" : validationReason;
                if (map == null || reason.Length > 0)
                    Console.WriteLine($"[MAP] {MapNames[i]}: ПРОВЕРКА НЕ ПРОЙДЕНА — {reason}");
                else Console.WriteLine($"[MAP] {MapNames[i]}: базовая проверка пройдена");
            }
            catch (Exception ex) { Console.WriteLine($"[MAP] {MapNames[i]}: ошибка чтения — {ex.Message}"); }
        }
    }

    // Приближённая проверка геометрической связности платформ по пределам прыжка.
    static bool ValidateMap(MapData map, out string reason)
    {
        reason = "";
        if (!float.IsFinite(map.SpawnX) || !float.IsFinite(map.SpawnY) ||
            !float.IsFinite(map.GoalX) || !float.IsFinite(map.GoalY) ||
            map.GoalW <= 0 || map.GoalH <= 0)
        { reason = "некорректные координаты появления или финиша"; return false; }
        var solids = map.Blocks.FindAll(b => (b.Type == SOLID || b.Type == NO_HOOK) && b.W > 0 && b.H > 0);
        if (solids.Count == 0) { reason = "нет твёрдых платформ"; return false; }
        var player = new Block { X=map.SpawnX, Y=map.SpawnY, W=PlayerW, H=PlayerH };
        foreach (var b in solids)
            if (Aabb(player.X, player.Y, player.W, player.H, new Block { X=b.X,Y=b.Y,W=b.W,H=b.H }))
            { reason = "точка появления пересекается с платформой"; return false; }

        var reachable = new bool[solids.Count];
        for (int i=0;i<solids.Count;i++)
        {
            var p=solids[i];
            float dx=MathF.Max(0,MathF.Max(p.X-(map.SpawnX+PlayerW),map.SpawnX-(p.X+p.W)));
            float dy=map.SpawnY+PlayerH-p.Y;
            if (dx<=300 && dy>=-220 && dy<=155) reachable[i]=true;
        }
        bool changed;
        do {
            changed=false;
            for(int i=0;i<solids.Count;i++) if(reachable[i])
                for(int j=0;j<solids.Count;j++) if(!reachable[j] && i!=j)
                {
                    var a=solids[i]; var b=solids[j];
                    float gap=MathF.Max(0,MathF.Max(b.X-(a.X+a.W),a.X-(b.X+b.W)));
                    float rise=a.Y-b.Y;
                    if(gap<=320 && rise<=155 && rise>=-220) { reachable[j]=true; changed=true; }
                }
        } while(changed);

        for(int i=0;i<solids.Count;i++)
        {
            var p=solids[i];
            bool nearGoal=map.GoalX+map.GoalW>=p.X-80 && map.GoalX<=p.X+p.W+80 &&
                          MathF.Abs(map.GoalY+map.GoalH-p.Y)<=260;
            if(reachable[i] && nearGoal) return true;
        }
        reason="не найдена приблизительная цепочка платформ от старта к финишу";
        return false;
    }
}
