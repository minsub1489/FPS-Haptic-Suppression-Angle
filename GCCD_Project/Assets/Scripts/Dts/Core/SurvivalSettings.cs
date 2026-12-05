using System;

namespace GCCD.Dts
{
    public enum SurvivalMode { Comparison, Simultaneous }

    [Serializable]
    public sealed class SurvivalSettings
    {
        public SurvivalMode mode;
        public int angle = 30, seed = 123456, comparisonCount = 2;
        public bool haptics = true;
        public int durationMs = 1000, nearStrength = 100, middleStrength = 80, farStrength = 60;
        public double limit = 180, firstWave = 3, cadence = 7;
        public double nearRadius = 12, farRadius = 24;
        public int minZombieCount = 2, maxZombieCount = 4;
        public float zombieSpeed = 3.8f, projectileSpeed = 12f, lookSensitivity = 1.8f, riseSeconds = .7f;
        public int health = 100, attackDamage = 20;
        public double attackGrace = 1, attackInterval = .85;
        public int magazine = 30, reserve = -1;
        public double reloadSeconds = 1.7, shotInterval = .13;

        public SurvivalSettings Copy() => (SurvivalSettings)MemberwiseClone();

        public void Validate()
        {
            Range("억제각(°)", angle, mode == SurvivalMode.Comparison ? 1 : 0, 180);
            if (mode == SurvivalMode.Comparison)
            {
                Range("전체 비교 시행 횟수(짝수)", comparisonCount, 2, 100);
                if (comparisonCount % 2 != 0)
                    throw new ArgumentException("전체 시행 횟수는 0°→억제각(A)과 억제각→0°(B) 횟수가 같도록 2 이상의 짝수로 입력하세요.");
            }
            Range("진동 시간(ms)", durationMs, 100, 5000);
            _ = Strengths;
            Range("라운드 제한 시간(초)", limit, 5, 600);
            Range("첫 등장(초)", firstWave, 0, limit - 1);
            Range("웨이브 간격(초)", cadence, 1, 90);
            Range("최소 등장 거리(m)", nearRadius, 4, 30);
            Range("최대 등장 거리(m)", farRadius, nearRadius + 2, 36);
            Range("웨이브당 최소 좀비 수", minZombieCount, 1, 12);
            Range("웨이브당 최대 좀비 수", maxZombieCount, minZombieCount, 12);
            Range("좀비 속도(m/s)", zombieSpeed, .5, 12);
            Range("투사체 속도(m/s)", projectileSpeed, 2, 60);
            Range("마우스 감도", lookSensitivity, .1, 8);
            Range("출현 동작(초)", riseSeconds, .1, 4);
            Range("플레이어 체력", health, 1, 10000);
            Range("좀비 공격 피해", attackDamage, 1, 10000);
            Range("공격 유예(초)", attackGrace, .1, 15);
            Range("좀비 공격 간격(초)", attackInterval, .15, 15);
            Range("탄창 크기", magazine, 1, 200);
            Range("예비 탄약", reserve, -1, 10000);
            Range("재장전 시간(초)", reloadSeconds, .1, 15);
            Range("발사 간격(초)", shotInterval, .05, 3);
            if (cadence < durationMs / 1000.0 + .2)
                throw new ArgumentException("진동과 다음 웨이브가 겹치지 않도록 웨이브 간격을 늘리세요.");
        }

        public MissionStrengths Strengths => new MissionStrengths(nearStrength,middleStrength,farStrength);

        static void Range(string label, double value, double minimum, double maximum)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < minimum || value > maximum)
                throw new ArgumentException($"{label} 값을 {minimum:g}~{maximum:g} 범위로 입력하세요.");
        }
    }
}
