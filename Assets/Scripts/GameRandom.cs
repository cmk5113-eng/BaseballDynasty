using System;

namespace BaseballDynasty
{
    // 저장 가능한 난수 스트림. Unity/.NET 내부 System.Random 구현에 의존하지 않는다.
    public sealed class GameRandom
    {
        private ulong _state;
        public GameRandom(int seed)
        {
            _state = unchecked((ulong)(long)seed + 0x9E3779B97F4A7C15UL);
            if (_state == 0UL) _state = 0xD1B54A32D192ED03UL;
        }
        private ulong NextBits()
        {
            unchecked
            {
                ulong x = _state;
                if (x == 0UL) x = 0xD1B54A32D192ED03UL;
                x ^= x >> 12; x ^= x << 25; x ^= x >> 27;
                _state = x;
                return x * 2685821657736338717UL;
            }
        }
        public double NextDouble() => (NextBits() >> 11) * (1.0 / 9007199254740992.0);
        public int Next(int max) => Next(0, max);
        public int Next(int min, int max)
        {
            if (min > max) throw new ArgumentOutOfRangeException(nameof(min));
            if (min == max) return min;
            ulong width = (ulong)((long)max - min);
            ulong threshold = unchecked(0UL - width) % width;
            ulong value;
            do { value = NextBits(); } while (value < threshold);
            return (int)((long)min + (long)(value % width));
        }
        public static int StableHash(string text)
        {
            unchecked
            {
                int hash = 17;
                if (text != null) foreach (char c in text) hash = hash * 31 + c;
                return hash;
            }
        }
    }
}
