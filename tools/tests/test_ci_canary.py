"""Temporary: fails on purpose to prove that CI reports a failing test."""

import unittest


class CiCanaryTest(unittest.TestCase):
    def test_fails_on_purpose(self) -> None:
        self.fail("deliberate failure to verify the ci check")


if __name__ == "__main__":
    unittest.main()
