using System;
using UnityEngine;

namespace TurnMeiro
{
    public class LevelDef
    {
        public string name;
        public string hint;
        public float par;       // ★3 の目標タイム（秒）
        public Action<TrackBuilder> build;
    }

    /// <summary>
    /// ステージ定義。タートル（現在位置と向き）を動かしながらコースを敷いていく。
    /// S=直進, T=左右カーブ(+右), Pt=上下カーブ(+上), Tw=ひねり, Helix=らせん, Loop=縦ループ, Gap=空中移動（落下）
    /// </summary>
    public static class Levels
    {
        public static readonly LevelDef[] All =
        {
            new LevelDef
            {
                name = "はじめの一歩",
                hint = "ドラッグ / WASD で部屋を傾け、Q・E / ホイールで回転。重力は常に画面の下！",
                par = 40f,
                build = b => b
                    .P(Prof.Channel, Palette.Yellow).Start().S(3.5f)
                    .T(90, 2.2f).S(2f)
                    .Pt(-28, 2.5f).S(2f).Pt(28, 2.5f)
                    .Checkpoint()
                    .T(-180, 1.9f).S(2f)
                    // ゆるやかなねじり：90°傾いて、また元に戻る（壁つきなので落ちにくい）
                    .P(Prof.Channel, Palette.Green).Tw(4f, 90).S(1f).Tw(4f, -90)
                    .P(Prof.Channel, Palette.Blue).S(1.5f).T(-90, 2f).S(2.5f)
                    .Goal()
            },
            new LevelDef
            {
                name = "坂道とカーブ",
                hint = "坂やカーブの手前で、先に部屋を傾けておくとスムーズ。緑の床は壁がないので慎重に。",
                par = 50f,
                build = b => b
                    .P(Prof.Channel, Palette.Teal).Start().S(2f)
                    .Pt(25, 2.5f).S(1.5f).Pt(-25, 2.5f).S(1f)
                    .T(90, 2.2f).S(1f)
                    .Pt(-30, 2.5f).S(1f).Pt(30, 2.5f).S(0.5f)
                    .Checkpoint().S(1f)
                    .P(Prof.HalfPipe, Palette.Yellow).T(-90, 2.2f).S(1.5f).T(-90, 2.2f)
                    // はじめての壁なし区間（幅は広め）
                    .P(Prof.Flat, Palette.Green).S(2.5f)
                    .P(Prof.Channel, Palette.Blue).S(1f).Helix(-180, 2.2f, -1.4f).S(1.5f)
                    .Goal()
            },
            new LevelDef
            {
                name = "らせん階段",
                hint = "壁のない床やせまい橋では、そっと傾けよう。Shift で微調整。",
                par = 70f,
                build = b => b
                    .P(Prof.Channel, Palette.Blue).Start().S(2f)
                    .Helix(-360, 2.4f, -2.8f).S(1f)
                    .P(Prof.Flat, Palette.Yellow).S(2f).T(90, 2.2f).S(1f)
                    .Checkpoint()
                    .P(Prof.HalfPipe, Palette.Green).T(90, 2f).S(2f)
                    .P(Prof.Beam, Palette.Red).S(3f)
                    .P(Prof.Channel, Palette.Blue).S(1.2f).T(90, 1.8f)
                    .Checkpoint()
                    .P(Prof.Tube, Palette.Purple).Pt(50, 2f).S(2.5f).Pt(-50, 2f)
                    .P(Prof.Rails, Palette.Teal).S(1.5f).T(-90, 2.4f).S(1.2f)
                    .P(Prof.Channel, Palette.Yellow).S(1.2f)
                    .Goal()
            },
            new LevelDef
            {
                name = "トゲの小道",
                hint = "赤いトゲに触れるとアウト。トゲのない側を通ろう。水色のバンパーは弾くだけ、紫のブロックは押してくる。",
                par = 70f,
                build = b => b
                    .P(Prof.Channel, Palette.Yellow).Start().S(2f)
                    // 壁のある通路で、片側だけのトゲ
                    .P(Prof.Channel, Palette.White).Spikes(0.5f, 1.0f, 0.4f, 0.55f).S(2f)
                    .P(Prof.Channel, Palette.Yellow).T(-90, 2f)
                    .P(Prof.Channel, Palette.White).Spikes(0.5f, 1.0f, -0.4f, 0.55f).S(2f)
                    .P(Prof.Channel, Palette.Blue).S(0.5f)
                    .Checkpoint().S(1f)
                    .P(Prof.HalfPipe, Palette.Green).Bumper(1.0f, 0.3f).Bumper(2.2f, -0.3f).S(3.2f)
                    .P(Prof.Channel, Palette.Blue).T(90, 2f).S(0.5f)
                    .Checkpoint().S(1f)
                    // ゆっくり押してくるブロック1つ
                    .P(Prof.Flat, Palette.Purple).Pusher(1.4f, -0.95f, 0.35f, 3.4f, 0f).S(2.8f)
                    .P(Prof.Channel, Palette.Yellow).S(1f).T(90, 2f).S(0.5f)
                    .Checkpoint().S(1f)
                    // 仕上げ：左右交互のトゲをジグザグに抜ける
                    .P(Prof.Channel, Palette.White).Spikes(0.4f, 0.8f, 0.4f, 0.55f).Spikes(2.2f, 0.8f, -0.4f, 0.55f).S(3.4f)
                    .P(Prof.Channel, Palette.Yellow).S(1.5f)
                    .Goal()
            },
            new LevelDef
            {
                name = "トゲと風車",
                hint = "赤いトゲ・赤いバーに触れるとアウト。オレンジの風車や紫のブロックに押し出されないように！",
                par = 90f,
                build = b => b
                    .P(Prof.Channel, Palette.Yellow).Start().S(2f).T(-90, 2f).S(0.5f)
                    .P(Prof.Flat, Palette.White)
                        .Spikes(0.3f, 1.4f, 0.4f, 0.5f).Spikes(2.4f, 1.4f, -0.4f, 0.5f).S(4.2f)
                    .P(Prof.Channel, Palette.Blue).T(-90, 2f)
                    .Checkpoint(0f).S(0.5f)   // 風車の腕（半径2）が届かない位置
                    .P(Prof.Flat, Palette.Orange).Sweeper(1.8f, 1.05f, 2.0f, 70f, false).S(3.6f)
                    .P(Prof.Channel, Palette.Blue).Pt(-25, 2.5f).Pt(25, 2.5f).S(0.5f)
                    // 分かれ道（まっすぐ進むとトゲの行き止まり）
                    .P(Prof.Channel, Palette.Pink).Pad(2.2f)
                    .Push().Exit(0, 2.2f).P(Prof.Channel, Palette.Red).S(1.2f).Spikes(0.1f, 0.9f, 0f, 1.3f).S(1.0f).Stopper().Pop()
                    .Exit(-90, 2.2f).P(Prof.Channel, Palette.Green).S(0.5f)
                    .Checkpoint().S(1f)   // 押し出しブロックまで約1空ける
                    .P(Prof.Flat, Palette.Purple)
                        .Pusher(1.0f, -0.95f, 0.35f, 2.6f, 0f).Pusher(2.6f, 0.95f, -0.35f, 2.6f, 0.5f).S(3.6f)
                    .P(Prof.Channel, Palette.Teal).Pt(-30, 2f).S(2f).Pt(30, 2f).T(-90, 2f)
                    .P(Prof.Channel, Palette.Red).Sweeper(1.5f, 0f, 0.62f, 100f, true).S(3f)
                    .P(Prof.HalfPipe, Palette.Yellow).Bumper(1.0f, 0.3f).Bumper(2.2f, -0.3f).S(3.2f)
                    .P(Prof.Channel, Palette.Green).S(1f)
                    .Goal()
            },
            new LevelDef
            {
                name = "垂直迷宮",
                hint = "壁をのぼる、落ちる、一回転。部屋を大きく回して、上下を入れ替えよう。",
                par = 110f,
                build = b => b
                    .P(Prof.Channel, Palette.Teal).Start().S(2f)
                    .Pt(90, 1.5f).S(2f).Pt(-90, 1.5f).S(0.5f)
                    .Checkpoint().S(0.5f)
                    .T(-90, 2f).S(1.5f)
                    // 端から落ちて下のコースへ
                    .Gap(0, -2.6f, -1.6f)
                    .P(Prof.Channel, Palette.Purple).Stopper(true).S(3.5f).T(-90, 2f)
                    .P(Prof.HalfPipe, Palette.Yellow).Pt(-90, 1.5f).S(2f).Pt(90, 1.5f).S(1f)
                    .Checkpoint().S(1f)
                    .P(Prof.Channel, Palette.Blue).Loop(1.5f, 2.2f).S(1f)
                    .P(Prof.Tube, Palette.Green).T(-90, 2f).Pt(40, 2f).S(2f).Pt(-40, 2f).S(1f)
                    .Checkpoint()
                    .P(Prof.Channel, Palette.Red).Tw(4f, 90f).S(0.5f).Tw(4f, -90f)
                    .P(Prof.Channel, Palette.Yellow).S(1f)
                    .Goal()
            },
            new LevelDef
            {
                name = "ねじれ回廊",
                hint = "ねじれた筒は、ねじれに合わせて部屋も回すとラク。段差から落ちて下のコースへ。",
                par = 120f,
                build = b => b
                    .P(Prof.Channel, Palette.Purple).Start().S(2f)
                    .P(Prof.Tube, Palette.Teal).Tw(4f, 180f).S(0.5f)
                    .P(Prof.Channel, Palette.Purple).S(1f).T(90, 2f).S(1f)
                    .Checkpoint().S(1f)
                    // 端から落ちて下のコースへ
                    .Gap(0, -2.6f, -1.6f)
                    .P(Prof.Channel, Palette.Blue).Stopper(true).S(3f).T(-90, 2f)
                    .P(Prof.HalfPipe, Palette.Yellow).Pt(60, 1.8f).S(1f).Pt(-60, 1.8f).S(1f)
                    .Checkpoint().S(1f)
                    .P(Prof.Channel, Palette.Red).Spikes(0.5f, 1.0f, 0.4f, 0.55f).S(2f)
                    .P(Prof.Channel, Palette.Blue).Loop(1.5f, 2.2f).S(1f)
                    .P(Prof.Channel, Palette.Green).T(-90, 2f).S(0.5f)
                    .Checkpoint().S(1f)
                    .P(Prof.HalfPipe, Palette.Purple).Tw(4f, 90f).S(0.5f).Tw(4f, -90f)
                    .P(Prof.Channel, Palette.Yellow).S(1.5f)
                    .Goal()
            },
            new LevelDef
            {
                name = "迷宮の核心",
                hint = "これまでの総まとめ。チェックポイントを確実に踏んでいこう。",
                par = 160f,
                build = b => b
                    .P(Prof.Channel, Palette.Red).Start().S(1.5f)
                    .Helix(360, 2.2f, 2.6f).S(0.5f)
                    .P(Prof.Rails, Palette.White).S(2.0f)
                    .Checkpoint().S(0.5f)   // 風車の腕が届かないカーブ手前
                    .T(-90, 2.2f).S(0.3f)
                    .P(Prof.Flat, Palette.Orange).Sweeper(1.6f, -1.05f, 2.0f, -80f, false).S(3.4f)
                    .P(Prof.Channel, Palette.Blue).T(-90, 2f)
                    .P(Prof.Tube, Palette.Purple).Tw(5f, 360f).Pt(-40, 2f).Pt(40, 2f)
                    .P(Prof.Channel, Palette.Blue).S(0.5f).Pad(2.4f)
                    .Push().Exit(0, 2.4f).P(Prof.Channel, Palette.Red).S(1.2f).Spikes(0.1f, 1.0f, 0f, 1.3f).S(1.0f).Stopper().Pop()
                    .Exit(-90, 2.4f).P(Prof.Channel, Palette.Green)
                    // 復活地点は壁のある緑の通路の中。トゲまで約1マス空ける
                    .Checkpoint().S(1f)
                    .P(Prof.Flat, Palette.Pink)
                        .Spikes(0.6f, 1.0f, -0.32f, 0.66f).Pusher(2.2f, 0.95f, -0.3f, 2.4f, 0.25f).S(3.4f)
                    .P(Prof.Channel, Palette.Teal).T(90, 2f).S(1f)
                    .Gap(0, -2.4f, 1.3f).Rot(180)
                    .P(Prof.HalfPipe, Palette.Yellow).Stopper(true).S(1.5f).Bumper(0.6f, 0.3f).Bumper(1.8f, -0.3f).S(3f)
                    .P(Prof.Channel, Palette.Blue).S(1.2f).T(-90, 2f)
                    .Checkpoint()
                    .T(90, 2f)
                    .P(Prof.Channel, Palette.Red).Sweeper(1.4f, 0f, 0.62f, 120f, true).Sweeper(3.4f, 0f, 0.62f, -120f, true, 90f).S(4.6f)
                    .P(Prof.Channel, Palette.Purple).T(90, 2f)
                    .P(Prof.Beam, Palette.Green).Tw(3f, -90f).S(0.5f).Tw(3f, 90f)
                    .P(Prof.Channel, Palette.Yellow).S(1.5f)
                    .Goal()
            },
        };
    }
}
