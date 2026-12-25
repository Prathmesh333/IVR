import unittest
import numpy as np
from neural_tts import shorten_long_pauses

class PauseTest(unittest.TestCase):
    def test_only_long_gaps_are_shortened(self):
        rate = 24000
        signal = np.full(rate // 2, 0.1, dtype=np.float32)
        short = np.zeros(rate // 5, dtype=np.float32)
        long = np.zeros(rate * 2, dtype=np.float32)
        original = np.concatenate([signal, short, signal, long, signal])
        result = shorten_long_pauses(original, rate)
        self.assertLess(len(result), len(original))
        self.assertEqual(np.count_nonzero(result), 3 * len(signal))
        self.assertGreaterEqual(len(result), 3 * len(signal) + len(short) + int(rate * 0.28))

if __name__ == "__main__":
    unittest.main()
