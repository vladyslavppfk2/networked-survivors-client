using System;

namespace Survivors.Protocol
{
    /// <summary>
    /// Рух гравця за одну команду. Мусить збігатися з Java PlayerMovement до останнього біта:
    /// клієнт рахує свій рух сам, не чекаючи сервера, і будь-яка розбіжність — це «смикання» на екрані.
    /// Явні (float) не зайві: вони не дають рушію рахувати проміжне значення з більшою точністю, ніж Java.
    /// </summary>
    public static class PlayerMovement
    {
        public const float BaseSpeed = 6f;
        /// <summary>Радіус тіла гравця, м (PlayerEntity.RADIUS на сервері).</summary>
        public const float Radius = 0.4f;

        /// <param name="heroSpeed">Швидкість героя без апгрейдів — її надсилає сервер.</param>
        public static float SpeedFor(float heroSpeed, int moveSpeedLevel) => (float)(heroSpeed * (float)(1 + (float)(0.08f * moveSpeedLevel)));

        public static void Step(ref float posX, ref float posY, int moveX, int moveY, float speed, float dt, GameMap map)
        {
            float x = (float)(Math.Max(-127f, moveX) / 127f);
            float y = (float)(Math.Max(-127f, moveY) / 127f);
            float lengthSquared = (float)((float)(x * x) + (float)(y * y));
            if (lengthSquared > 1f)
            {
                float length = (float)Math.Sqrt(lengthSquared);
                x = (float)(x / length);
                y = (float)(y / length);
            }
            float velX = (float)(x * speed);
            float velY = (float)(y * speed);
            map.Move(ref posX, ref posY, (float)(posX + (float)(velX * dt)), (float)(posY + (float)(velY * dt)), Radius);
        }
    }
}
