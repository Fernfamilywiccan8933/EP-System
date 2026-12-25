# Local bid advisory

Assigned reviewers can request notes for a released PDF from the tender's **Opening and evaluation** section. Technical envelopes become available after technical opening. Financial envelopes become available after financial opening and only for bids that passed technical review.

The API sends one eligible PDF and up to 6,000 characters of published tender requirements in the selected interface language. FastAPI extracts text from up to five pages, with a 6,000-character limit, before calling Ollama. Scans without selectable text need manual review. Advisory notes are displayed for the current review session. The API audits document access with the purpose `advisory`. Official scores, rankings, and awards are managed by their existing workflows.

For draft checklists, the service samples up to twelve pages of the publisher's PDF with a 7,000-character limit. It keeps suggestions with a source quote found on the stated PDF page and reports partial coverage. The publisher confirms the saved checklist.

Draft item extraction uses the same PDF limits and preserves line breaks to help read item tables. It verifies each candidate against the quoted PDF page, leaves unsupported quantities, units, and bilingual text blank, and provides a reason for the suggestion. Extracted rows are proposed for publisher review. The regular tender draft API saves selected items, using the same validation as manually entered rows.

Once the technical envelope is released, **Generate review notes** compares the bid's readable text with each confirmed checklist entry. Each finding includes a reason. Cited findings display a verified bid quote and PDF page, and display the original tender quote when the confirmed entry has one. The comparison samples up to twelve pages and 7,000 characters from the bid. Missing evidence applies to the sample, and unreadable documents or unverified citations require manual review. Tenders without a confirmed checklist and financial envelopes use the general notes workflow. The reviewer still records the official technical evaluation.

## Run locally on Windows

From the repository root, install the service dependencies:

```powershell
python -m venv src/services/ai-advisory/.venv
& src/services/ai-advisory/.venv/Scripts/python.exe -m pip install -r src/services/ai-advisory/requirements.txt
```

Generate a signing key in the PowerShell session you use to launch the API. Start FastAPI in a child process so it inherits the same key.

```powershell
$env:Advisory__SigningKey = [Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
$env:ADVISORY_PROVIDER = 'stub'
Start-Process -WindowStyle Hidden -FilePath (Resolve-Path src/services/ai-advisory/.venv/Scripts/python.exe) -ArgumentList @(
    '-m', 'uvicorn', 'main:app', '--host', '127.0.0.1', '--port', '8001'
) -WorkingDirectory (Resolve-Path src/services/ai-advisory)
```

Start the .NET API from the same PowerShell session using the database and bid document configuration in the [project README](../../../README.md). FastAPI uses loopback and accepts only requests signed with the shared key.

For model-generated notes, configure Ollama for local-only operation with `OLLAMA_NO_CLOUD=1`, restart Ollama to apply it, and confirm `ollama list` shows `hf.co/ggml-org/Qwen3.5-4B-GGUF:Q4_K_M`. Set `ADVISORY_PROVIDER` to `local` before launching FastAPI. This provider uses the [Ollama structured chat API](https://docs.ollama.com/capabilities/structured-outputs) at `127.0.0.1:11434`. The stub needs no Ollama process and returns a bilingual demo response after PDF extraction.

## Run service tests

From `src/services/ai-advisory`, run:

```powershell
& .venv/Scripts/python.exe -m unittest -v
```
