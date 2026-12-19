import os
import subprocess
import sys
from pathlib import Path

import pytest

REPOSITORY = Path(__file__).resolve().parents[2]
SAMPLES = REPOSITORY / "python-samples"
SCRIPTS = [
    *sorted((SAMPLES / "Documentation").glob("*.py")),
    SAMPLES / "PythonInteroperability" / "best_so_far_curve.py",
]


# Each script loads its own .NET runtime, so it runs in its own process. The documentation
# tells readers to run its scripts from the repository root.
@pytest.mark.parametrize("script", SCRIPTS, ids=lambda script: script.relative_to(SAMPLES).as_posix())
def test_script_runs_without_errors(script):
    environment = {**os.environ, "MPLBACKEND": "Agg"}

    completed = subprocess.run([sys.executable, str(script)], cwd=REPOSITORY, env=environment)

    assert completed.returncode == 0
