# Run from the extracted package root in PowerShell after installing Git and GitHub CLI.
$ErrorActionPreference = 'Stop'
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) { throw 'Install GitHub CLI (gh) first: winget install GitHub.cli' }
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Install Git first: winget install Git.Git' }
gh auth status
if ($LASTEXITCODE -ne 0) { gh auth login }
$repo = 'WindowAnchor'
if (-not (Test-Path .git)) { git init; git branch -M main }
git add .
git commit -m 'Initial WindowAnchor baseline and CI' 2>$null
# Repository creation is public as requested. If it already exists, do not overwrite it.
gh repo create $repo --public --source . --remote origin --push
if ($LASTEXITCODE -ne 0) { throw 'Repository creation failed. Check GitHub login and whether WindowAnchor already exists.' }
$repoFull = (gh repo view --json nameWithOwner --jq '.nameWithOwner').Trim()
foreach ($label in @('enhancement','testing','phase-3.1a','priority:critical','priority:high')) {
  gh label create $label --repo $repoFull --force 2>$null
}
$due = ''
gh api -X POST "repos/$repoFull/milestones" -f title='WindowAnchor v0.3 - Phase 3.1A' -f description='Monitor identification and diagnostics, read-only' | Out-Null
$milestone = (gh api "repos/$repoFull/milestones" --jq '.[] | select(.title=="WindowAnchor v0.3 - Phase 3.1A") | .number' | Select-Object -First 1)
foreach ($id in 1..8) {
  $key = 'WA-301-{0:D2}' -f $id
  $title = switch ($id) {
    1 {'Define monitor models and change-event contracts'}
    2 {'Add testable monitor provider abstraction'}
    3 {'Implement ScreenMonitorProvider active-display enumeration'}
    4 {'Implement MonitorManager refresh and snapshot comparison'}
    5 {'Subscribe safely to Windows display changes'}
    6 {'Integrate MonitorManager without changing WindowAnchor UI or locking'}
    7 {'Add automated MonitorManager tests'}
    8 {'Validate WA-301 on laptop and external monitors'}
  }
  $labels = if ($id -eq 7) {'testing,phase-3.1a,priority:high'} elseif ($id -eq 8) {'testing,phase-3.1a,priority:critical'} else {'enhancement,phase-3.1a,priority:critical'}
  gh issue create --repo $repoFull --title "$key`: $title" --body-file ".github/issue-drafts/$key.md" --label $labels --milestone 'WindowAnchor v0.3 - Phase 3.1A'
  if ($LASTEXITCODE -ne 0) { throw "Issue creation failed at $key" }
}
Write-Host "Repository and issues created: $repoFull"
Write-Host 'Optional: Create a GitHub Project board in the GitHub website (Projects tab).'
