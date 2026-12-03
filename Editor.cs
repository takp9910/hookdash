using System;
using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace DdNetProto;

static partial class Program
{
    static int editorBlockType = SOLID;

    static void UpdateEditor()
    {
        float camSpeed = 500f * GetFrameTime();
        if (IsKeyDown(KeyboardKey.A) || IsKeyDown(KeyboardKey.Left))  editorCamPos.X -= camSpeed;
        if (IsKeyDown(KeyboardKey.D) || IsKeyDown(KeyboardKey.Right)) editorCamPos.X += camSpeed;
        if (IsKeyDown(KeyboardKey.W) || IsKeyDown(KeyboardKey.Up))    editorCamPos.Y -= camSpeed;
        if (IsKeyDown(KeyboardKey.S) || IsKeyDown(KeyboardKey.Down))  editorCamPos.Y += camSpeed;

        if (IsKeyPressed(KeyboardKey.One)) editorBlockType = SOLID;
        if (IsKeyPressed(KeyboardKey.Two)) editorBlockType = KILL;
        if (IsKeyPressed(KeyboardKey.Three)) editorBlockType = NO_HOOK;

        Vector2 mouseWorld = GetMousePosition() + editorCamPos;
        float snapX = MathF.Floor(mouseWorld.X / GridSize) * GridSize;
        float snapY = MathF.Floor(mouseWorld.Y / GridSize) * GridSize;

        if (IsMouseButtonPressed(MouseButton.Left))
        {
            bool exists = false;
            foreach (var b in blocks)
                if (b.X == snapX && b.Y == snapY && b.W == GridSize && b.H == GridSize && b.Type == editorBlockType)
                { exists = true; break; }
            if (!exists) blocks.Add(new Block { X = snapX, Y = snapY, W = GridSize, H = GridSize, Type = editorBlockType });
        }

        // ПКМ удаляет любой блок под курсором, независимо от типа.
        if (IsMouseButtonPressed(MouseButton.Right))
            blocks.RemoveAll(b => mouseWorld.X >= b.X && mouseWorld.X < b.X + b.W &&
                                  mouseWorld.Y >= b.Y && mouseWorld.Y < b.Y + b.H);

        // ENTER/F1 сохраняет новую пользовательскую карту в CustomMaps.
        if (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.F1))
        {
            SaveCustomMap();
            currentScreen = GameScreen.Menu;
        }
        if (IsKeyPressed(KeyboardKey.Escape))
        {
            LoadMapOrCreateDefault("map.json");
            currentScreen = GameScreen.Menu;
        }

        BeginDrawing();
        DrawRectangleGradientV(0, 0, GetScreenWidth(), GetScreenHeight(), new Color(16, 21, 40, 255), new Color(7, 10, 18, 255));

        Camera2D cam = new()
        {
            Target = new Vector2(editorCamPos.X + GetScreenWidth() / 2f, editorCamPos.Y + GetScreenHeight() / 2f),
            Offset = new Vector2(GetScreenWidth() / 2f, GetScreenHeight() / 2f),
            Zoom = 1f
        };

        BeginMode2D(cam);
        DrawGrid(editorCamPos);
        DrawBlocks(editorCamPos);
        DrawGoal();
        Color preview = editorBlockType == SOLID ? new Color(120, 200, 255, 255) :
                        editorBlockType == KILL ? new Color(255, 75, 100, 255) : new Color(200, 145, 255, 255);
        DrawRectangleLinesEx(new Rectangle(snapX, snapY, GridSize, GridSize), 2f, preview);
        EndMode2D();

        DrawRectangle(0, 0, 540, 205, new Color(0, 0, 0, 205));
        DrawTextEx(gameFont, Ui("РЕДАКТОР КАРТ", "MAP EDITOR"), new Vector2(16, 12), 24f, 1f, Color.White);
        DrawTextEx(gameFont, Ui("ЛКМ — поставить блок | ПКМ — удалить", "LMB - place | RMB - remove"), new Vector2(16, 44), 17f, 1f, new Color(185, 198, 224, 255));
        DrawTextEx(gameFont, Ui("1 — платформа", "1 - solid platform"), new Vector2(16, 72), 17f, 1f, new Color(120, 200, 255, 255));
        DrawTextEx(gameFont, Ui("2 — шипы (убивают)", "2 - spikes (lethal)"), new Vector2(16, 96), 17f, 1f, new Color(255, 100, 125, 255));
        DrawTextEx(gameFont, Ui("3 — нельзя зацепить крюком", "3 - hook-proof platform"), new Vector2(16, 120), 17f, 1f, new Color(200, 145, 255, 255));
        string selected = editorBlockType == SOLID ? Ui("Выбран блок: платформа", "Selected: platform") :
                         editorBlockType == KILL ? Ui("Выбраны: шипы", "Selected: spikes") : Ui("Выбран блок: без крюка", "Selected: no-hook");
        DrawTextEx(gameFont, selected, new Vector2(16, 148), 16f, 1f, Color.White);
        DrawTextEx(gameFont, Ui("WASD — камера | ENTER — сохранить | ESC — выйти", "WASD - camera | ENTER - save | ESC - exit"), new Vector2(16, 176), 15f, 1f, new Color(75, 224, 138, 255));

        EndDrawing();
    }
}
