# Upstream sync

The **Propose upstream sync** workflow compares `ppy/osu:master` with
`RuJect/osu-oss:master`. A manual run previews the merge by default. From
`master`, select **publish** to try opening a PR with the built-in Forgejo
token. The workflow never pushes to `master` or merges a PR.

After verifying the first manual publish, add the repository Actions variable
`UPSTREAM_SYNC_ENABLED` with value `true` to enable daily publishing at 03:37
UTC. Unset the variable to pause it. No personal token or runner changes are
needed if the existing runner and the built-in token can publish.

Review and merge the PR with a **merge commit**, not squash or rebase. Only one
sync PR can be open at a time; a new upstream snapshot does not update an open
PR. A conflict fails the run and lists the conflicting files without publishing
anything. Resolve that sync manually before expecting automation to resume.

Sync branches are intentionally outside the branch filters of the GitHub
mirror. The publishing job does not run code from the proposed changes, and
its built-in token does not trigger other workflows. Review any workflow
changes in the PR and run separate build/test checks before merging.
