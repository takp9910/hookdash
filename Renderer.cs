using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace DdNetProto;

static partial class Program
{
    static void RenderGame(float alpha)
    {
        Vector2 renderPlayer = Vector2.Lerp(prevState.PlayerPos, currState.PlayerPos, alpha);
        Vector2 renderCam    = Vector2.Lerp(prevState.CamPos, currState.CamPos, alpha);
        Vector2 renderHook   = currState.HookPos;
        if (prevState.Hooked && currState.Hooked) renderHook = Vector2.Lerp(prevState.HookPos, currState.HookPos, alpha);

        DrawRectangleGradientV(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(16, 21, 40, 255), new Color(7, 10, 18, 255));

        Camera2D cam = new()
        {
            Target = new Vector2(renderCam.X + GetScreenWidth() / 2f, renderCam.Y + GetScreenHeight() / 2f),
            Offset = new Vector2(GetScreenWidth() / 2f, GetScreenHeight() / 2f),
            Zoom   = 1f
        };

        BeginMode2D(cam);
        DrawGrid(renderCam);
        DrawBlocks(renderCam);
        DrawGoal();
        if (currState.Hooked) DrawHook(renderPlayer, renderHook);

        if (currState.LaserActive)
        {
            Vector2 center = renderPlayer + new Vector2(PlayerW / 2, PlayerH / 2);
            DrawLineEx(center, currState.LaserEnd, 2f, new Color(255, 60, 60, 255));
            DrawLineEx(center, currState.LaserEnd, 4f, new Color(255, 100, 100, 100));
            DrawCircleV(currState.LaserEnd, 4f, new Color(255, 100, 100, 255));
        }
            
        DrawPlayer(renderPlayer, renderCam);
        EndMode2D();

        DrawHud();
        if (currState.Won) DrawWinOverlay();
    }

    static void LoadGameFont()
    {
        string fontsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] fontPaths = { Path.Combine(fontsFolder, "arial.ttf"), Path.Combine(fontsFolder, "segoeui.ttf"), "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf" };
        string fontPath = "";
        foreach (var p in fontPaths) if (File.Exists(p)) { fontPath = p; break; }

        if (string.IsNullOrEmpty(fontPath)) { gameFont = GetFontDefault(); ownsGameFont = false; hasUnicodeFont = false; return; }

        // Весь ASCII, кириллица и длинное тире
        var list = new List<int>();
        for (int c = 32; c <= 126; c++) list.Add(c);
        for (int c = 0x0400; c <= 0x045F; c++) list.Add(c);
        list.Add(0x2014);
        int[] codepoints = list.ToArray();

        gameFont = LoadFontEx(fontPath, 32, codepoints, codepoints.Length);
        SetTextureFilter(gameFont.Texture, TextureFilter.Bilinear);
        ownsGameFont = true;
        hasUnicodeFont = true;
    }

    static string Ui(string ru, string en) => hasUnicodeFont ? ru : en;

    static void DrawGrid(Vector2 cam)
    {
        const int gs = 100;
        float left = cam.X - gs, top = cam.Y - gs, right = cam.X + GetScreenWidth() + gs, bottom = cam.Y + GetScreenHeight() + gs;
        int x0 = (int)MathF.Floor(left / gs) * gs, y0 = (int)MathF.Floor(top  / gs) * gs;
        var dot = new Color(120, 160, 255, 20);
        for (int x = x0; x < right; x += gs) for (int y = y0; y < bottom; y += gs) DrawRectangle(x, y, 2, 2, dot);
    }

    static void DrawBlocks(Vector2 cam)
    {
        float left = cam.X - 60, right = cam.X + GetScreenWidth() + 60, top = cam.Y - 60, bottom = cam.Y + GetScreenHeight() + 60;
        var fill = new Color(38, 49, 77, 255);
        var line = new Color(79, 107, 168, 255);
        var hi = new Color(150, 200, 255, 50);

        foreach (var b in blocks)
        {
            if (b.X > right || b.X + b.W < left || b.Y > bottom || b.Y + b.H < top) continue;
            if (b.Type == SOLID || b.Type == NO_HOOK)
            {
                var rect = new Rectangle(b.X, b.Y, b.W, b.H);
                float minSize = MathF.Max(1f, MathF.Min(b.W, b.H));
                float r = MathF.Min(0.32f, 7f / minSize);
                Color blockFill = b.Type == NO_HOOK ? new Color(105, 75, 145, 255) : fill;
                Color blockLine = b.Type == NO_HOOK ? new Color(190, 145, 245, 255) : line;
                DrawRectangleRounded(rect, r, 6, blockFill);
                DrawRectangleRoundedLines(rect, r, 6, 1f, blockLine);
                DrawRectangle((int)(b.X + 3), (int)(b.Y + 3), (int)MathF.Max(0, b.W - 6), 3, hi);
                if (b.Type == NO_HOOK)
                {
                    DrawLineEx(new Vector2(b.X + 5, b.Y + b.H - 5), new Vector2(b.X + b.W - 5, b.Y + 5), 2f, new Color(230, 205, 255, 220));
                }
            }
            else
            {
                DrawRectangle((int)b.X, (int)b.Y, (int)b.W, (int)b.H, new Color(44, 8, 18, 255));
                const int step = 24;
                int sx = (int)(b.X + MathF.Max(0, MathF.Floor((left - b.X) / step)) * step);
                int ex = (int)MathF.Min(b.X + b.W, right + step);
                var spike = new Color(214, 58, 92, 255);
                for (int x = sx; x < ex; x += step) DrawTriangle(new Vector2(x, b.Y), new Vector2(x + step, b.Y), new Vector2(x + step / 2f, b.Y - 15), spike);
                DrawRectangle((int)b.X, (int)b.Y, (int)b.W, 4, new Color(255, 120, 150, 64));
            }
        }
    }

    static void DrawGoal()
    {
        var center = new Vector2(goalPos.X + goalSize.X / 2, goalPos.Y + goalSize.Y / 2);
        for (int i = 6; i >= 1; i--) DrawCircle((int)center.X, (int)center.Y, 110f * i / 6f, new Color(75, 224, 138, 7 * (7 - i)));
        DrawRectangle((int)(goalPos.X + 9), (int)goalPos.Y, 5, (int)goalSize.Y, new Color(201, 214, 240, 255));
        DrawTriangle(new Vector2(goalPos.X + 14, goalPos.Y + 6), new Vector2(goalPos.X + 14, goalPos.Y + 50), new Vector2(goalPos.X + goalSize.X, goalPos.Y + 28), new Color(75, 224, 138, 255));
    }

    static void DrawHook(Vector2 playerPos, Vector2 hookPos)
    {
        var center = playerPos + new Vector2(PlayerW / 2, PlayerH / 2);
        DrawLineEx(center, hookPos, 3f, new Color(150, 230, 255, 255));
        DrawCircle((int)hookPos.X, (int)hookPos.Y, 7f, new Color(168, 236, 255, 255));
    }

    static void DrawPlayer(Vector2 pos, Vector2 cam)
    {
        var center = pos + new Vector2(PlayerW / 2, PlayerH / 2);
        float r = PlayerW / 2;
        
        for (int i = 3; i >= 1; i--) DrawCircle((int)center.X, (int)center.Y, r + 6 * i, new Color(90, 200, 255, 30 * (4 - i)));
        DrawCircle((int)center.X, (int)center.Y, r, new Color(42, 159, 214, 255));
        DrawCircleLines((int)center.X, (int)center.Y, r, new Color(226, 249, 255, 255));

        Vector2 d = GetMousePosition() + cam - center;
        float a = MathF.Atan2(d.Y, d.X);
        float ex = MathF.Cos(a) * 4, ey = MathF.Sin(a) * 4;
        var eye = new Color(7, 19, 31, 255);
        DrawCircle((int)(center.X - 4 + ex), (int)(center.Y - 3 + ey), 3f, eye);
        DrawCircle((int)(center.X + 4 + ex), (int)(center.Y - 3 + ey), 3f, eye);

        // Atan2 не даёт NaN, даже если курсор точно в центре игрока
        Vector2 weaponDir = new(MathF.Cos(a), MathF.Sin(a));
        if (currState.CurrentWeapon == WeaponType.Gun)
        {
            Vector2 gunPos = center + weaponDir * (r + 5);
            DrawCircleV(gunPos, 5f, new Color(80, 80, 80, 255));
            DrawLineEx(center, gunPos, 6f, new Color(80, 80, 80, 255));
        }
        else
        {
            float swingAngle = currState.AttackAnim > 0 ? (currState.AttackAnim * MathF.PI - MathF.PI/2) : 0;
            float wAngle = a + swingAngle;
            Vector2 hammerPos = center + new Vector2(MathF.Cos(wAngle), MathF.Sin(wAngle)) * (r + 10);
            
            DrawLineEx(center, hammerPos, 6f, new Color(120, 80, 40, 255));
            DrawCircleV(hammerPos, 10f, new Color(180, 180, 180, 255));
        }
    }

    static void DrawHud()
    {
        var c = new Color(185, 198, 224, 255);
        DrawTextEx(gameFont, Ui("A / D  — движение", "A / D  - move"), new Vector2(16, 14), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("Space  — прыжок", "Space  - jump"), new Vector2(16, 36), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("ПКМ    — крюк (УДЕРЖИВАЙ)", "RMB    - hook (HOLD)"), new Vector2(16, 58), 18f, 1f, new Color(120, 200, 255, 255));
        DrawTextEx(gameFont, Ui("ЛКМ    — атака", "LMB    - attack"), new Vector2(16, 80), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("1/2    — смена оружия", "1/2    - switch weapon"), new Vector2(16, 102), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("R      — рестарт", "R      - restart"), new Vector2(16, 124), 18f, 1f, c);
        DrawTextEx(gameFont, Ui("ESC    — пауза", "ESC    - pause"), new Vector2(16, 146), 18f, 1f, c);

        string weaponName = currState.CurrentWeapon == WeaponType.Hammer ? Ui("Молоток", "Hammer") : Ui("Пистолет", "Gun");
        DrawTextEx(gameFont, weaponName, new Vector2(GetScreenWidth() - 150, GetScreenHeight() - 40), 24f, 1f, Color.White);
    }

    static void DrawWinOverlay()
    {
        DrawRectangle(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(6, 9, 16, 200));
        string t = Ui("УРОВЕНЬ ПРОЙДЕН!", "LEVEL COMPLETE!");
        string s = Ui("Нажми R, чтобы пройти заново", "Press R to restart");
        Vector2 tw = MeasureTextEx(gameFont, t, 42f, 2f), sw = MeasureTextEx(gameFont, s, 20f, 2f);
        int cx = GetScreenWidth() / 2, cy = GetScreenHeight() / 2;
        DrawTextEx(gameFont, t, new Vector2(cx - tw.X / 2, cy - 40), 42f, 2f, new Color(234, 243, 255, 255));
        DrawTextEx(gameFont, s, new Vector2(cx - sw.X / 2, cy + 20), 20f, 2f, new Color(143, 165, 201, 255));
    }
}
