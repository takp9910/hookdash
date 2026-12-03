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
    // ─── ЛОГИКА ───
    static void Shoot(ref GameState state, Vector2 mouseWorld)
    {
        Vector2 center = state.PlayerPos + new Vector2(PlayerW / 2, PlayerH / 2);
        Vector2 dir = mouseWorld - center;
        if (dir.LengthSquared() < 1f) return;
        dir = Vector2.Normalize(dir);

        float dist = 0;
        while (dist < GUN_RANGE)
        {
            float cx = center.X + dir.X * dist;
            float cy = center.Y + dir.Y * dist;
            if (PointInSolid(cx, cy)) break;
            dist += 4f;
        }

        state.LaserEnd = center + dir * dist;
        state.LaserActive = true;
        state.AttackTimer = GUN_DELAY;
        state.PlayerVel -= dir * 1.5f;
    }

    static void SwingHammer(ref GameState state, Vector2 mouseWorld)
    {
        Vector2 center = state.PlayerPos + new Vector2(PlayerW / 2, PlayerH / 2);
        Vector2 dir = mouseWorld - center;
        if (dir.LengthSquared() < 1f) return;
        dir = Vector2.Normalize(dir);

        state.AttackTimer = HAMMER_DELAY;
        state.AttackAnim = 1.0f;

        if (!state.OnGround && dir.Y > 0.5f && state.Jumps < 2)
        {
            state.PlayerVel.Y = -JUMP * 0.8f;
            state.Jumps = 2; 
        }
        state.PlayerVel += dir * 2.0f;
    }

    static void Update(ref GameState state, int dir, bool jumpPressed, bool hookHeld, bool hookPressed, bool attack)
    {
        if (state.Won) return;
        if (state.AttackTimer > 0) state.AttackTimer -= FixedDt;
        if (state.AttackAnim > 0) state.AttackAnim -= FixedDt * 4f;

        Vector2 mouseWorld = GetMousePosition() + state.CamPos;

        if (attack && state.AttackTimer <= 0)
        {
            if (state.CurrentWeapon == WeaponType.Gun) Shoot(ref state, mouseWorld);
            else if (state.CurrentWeapon == WeaponType.Hammer) SwingHammer(ref state, mouseWorld);
        }
        if (state.LaserActive && state.AttackTimer <= 0) state.LaserActive = false;

        if (dir != 0)
        {
            float accel = state.Hooked ? 360f / 3600f : (state.OnGround ? 1296f / 3600f : 792f / 3600f);
            state.PlayerVel.X += dir * accel;
            if (!state.Hooked)
            {
                if (dir > 0 && state.PlayerVel.X > MOVE) state.PlayerVel.X = MathF.Max(MOVE, state.PlayerVel.X - (720f / 3600f));
                if (dir < 0 && state.PlayerVel.X < -MOVE) state.PlayerVel.X = MathF.Min(-MOVE, state.PlayerVel.X + (720f / 3600f));
            }
        }
        else if (!state.Hooked)
        {
            float fr = (state.OnGround ? 1152f : 126f) / 3600f;
            if (MathF.Abs(state.PlayerVel.X) <= fr) state.PlayerVel.X = 0;
            else state.PlayerVel.X -= MathF.Sign(state.PlayerVel.X) * fr;
        }

        if (jumpPressed && state.Jumps < 2)
        {
            state.PlayerVel.Y = -JUMP;
            state.Jumps++;
            state.OnGround = false;
        }

        if (hookPressed)
        {
            Vector2 center = state.PlayerPos + new Vector2(PlayerW / 2, PlayerH / 2);
            Vector2 d = mouseWorld - center;
            if (d.LengthSquared() > 1f)
            {
                d = Vector2.Normalize(d);
                for (float dist = 0; dist <= HOOK_RANGE; dist += 4f)
                {
                    if (PointInHookable(center.X + d.X * dist, center.Y + d.Y * dist))
                    {
                        state.Hooked = true;
                        state.HookPos = new Vector2(center.X + d.X * dist, center.Y + d.Y * dist);
                        break;
                    }
                }
            }
        }
        if (!hookHeld) state.Hooked = false;

        state.PlayerVel.Y += GRAV;

        if (state.Hooked)
        {
            Vector2 center = state.PlayerPos + new Vector2(PlayerW / 2, PlayerH / 2);
            Vector2 toHook = state.HookPos - center;
            float d = toHook.Length();
            if (d > 34f)
            {
                toHook /= d;
                state.PlayerVel.X += toHook.X * HOOK_PULL;
                state.PlayerVel.Y += toHook.Y * HOOK_PULL;
            }
        }

        float sp = state.PlayerVel.Length();
        if (sp > MAX_SPEED) state.PlayerVel *= MAX_SPEED / sp;

        state.PlayerPos.X += state.PlayerVel.X;
        foreach (var b in blocks)
        {
            if ((b.Type != SOLID && b.Type != NO_HOOK) || !Aabb(state.PlayerPos.X, state.PlayerPos.Y, PlayerW, PlayerH, b)) continue;
            if (state.PlayerVel.X > 0)      state.PlayerPos.X = b.X - PlayerW;
            else if (state.PlayerVel.X < 0) state.PlayerPos.X = b.X + b.W;
            state.PlayerVel.X = 0;
        }

        state.PlayerPos.Y += state.PlayerVel.Y;
        state.OnGround = false;
        foreach (var b in blocks)
        {
            if ((b.Type != SOLID && b.Type != NO_HOOK) || !Aabb(state.PlayerPos.X, state.PlayerPos.Y, PlayerW, PlayerH, b)) continue;
            if (state.PlayerVel.Y > 0)      { state.PlayerPos.Y = b.Y - PlayerH; state.OnGround = true; }
            else if (state.PlayerVel.Y < 0) { state.PlayerPos.Y = b.Y + b.H; }
            state.PlayerVel.Y = 0;
        }
        if (state.OnGround) state.Jumps = 0;

        foreach (var b in blocks)
            if (b.Type == KILL && Aabb(state.PlayerPos.X, state.PlayerPos.Y, PlayerW, PlayerH, b)) { Respawn(ref state); return; }
        if (state.PlayerPos.Y > 2200) { Respawn(ref state); return; }

        if (Aabb(state.PlayerPos.X, state.PlayerPos.Y, PlayerW, PlayerH, new Block { X = goalPos.X, Y = goalPos.Y, W = goalSize.X, H = goalSize.Y }))
            state.Won = true;

        float tx = state.PlayerPos.X + PlayerW / 2 - GetScreenWidth()  / 2f;
        float ty = state.PlayerPos.Y + PlayerH / 2 - GetScreenHeight() / 2f;
        float k = MathF.Min(1, 10f / 60f);
        state.CamPos.X += (tx - state.CamPos.X) * k;
        state.CamPos.Y += (ty - state.CamPos.Y) * k;
    }

    static void Respawn(ref GameState state)
    {
        state.PlayerPos = spawn;
        state.PlayerVel = Vector2.Zero;
        state.Jumps = 0;
        state.OnGround = false;
        state.Hooked = false;
        state.Won = false;
        state.CamPos = new Vector2(state.PlayerPos.X + PlayerW / 2 - GetScreenWidth() / 2f, state.PlayerPos.Y + PlayerH / 2 - GetScreenHeight() / 2f);
        state.CurrentWeapon = WeaponType.Hammer;
        state.AttackTimer = 0;
        state.AttackAnim = 0;
        state.LaserActive = false;
        prevState = state; 
    }

    static bool PointInSolid(float x, float y)
    {
        foreach (var b in blocks)
            if ((b.Type == SOLID || b.Type == NO_HOOK) && x >= b.X && x <= b.X + b.W && y >= b.Y && y <= b.Y + b.H) return true;
        return false;
    }

    static bool PointInHookable(float x, float y)
    {
        foreach (var b in blocks)
            if (b.Type == SOLID && x >= b.X && x <= b.X + b.W && y >= b.Y && y <= b.Y + b.H) return true;
        return false;
    }

    static bool Aabb(float x, float y, float w, float h, Block b) => x < b.X + b.W && x + w > b.X && y < b.Y + b.H && y + h > b.Y;

}
