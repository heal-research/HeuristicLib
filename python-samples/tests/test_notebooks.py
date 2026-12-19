from pathlib import Path

import nbformat
import pytest
from nbclient import NotebookClient

NOTEBOOKS = sorted((Path(__file__).resolve().parents[1] / "PythonInteroperability").glob("*.ipynb"))


# The notebook runs in memory, so the committed file and its outputs stay unchanged.
@pytest.mark.parametrize("notebook", NOTEBOOKS, ids=lambda notebook: notebook.name)
def test_notebook_runs_without_errors(notebook):
    content = nbformat.read(notebook, as_version=nbformat.NO_CONVERT)
    client = NotebookClient(content, kernel_name="python3", resources={"metadata": {"path": str(notebook.parent)}})

    client.execute()
