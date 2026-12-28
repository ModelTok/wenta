---
name: Change
does: takes a goal to a merged change that was seen working
starts: a goal from the owner, or an item from "Find work"
done: it is merged and seen working, and a second agent found nothing open
---
# Change

## 1. Decide
- By: lead

Write down the result wanted, the approach, how to check it and how to undo it. Settle open choices yourself and
note why.

## 2. Build
- By: builder
- Uses: check

Code, configuration, tests and docs together. Run the check.

## 3. Review
- By: wenta-csharp-reviewer
- Uses: check
- Next: build, when a finding breaks something
- Next: merge, when nothing is open

A fresh session that did not write it. After three rounds with the same kind of finding, the lead changes the
approach.

## 4. Merge
- By: lead
- Uses: check
- Asks: the owner, only when it touches something under "Ask first" in `AGENTS.md`
- Next: build, when a check is red
- Next: see-it-work, when it is merged

Open the pull request and fix failed checks at the cause. Merge with squash. Pin the merge to the head that was
reviewed.

## 5. See it work
- By: lead
- Uses: check
- Next: build, when it does not work, after reverting the change if it does harm
- Next: end, when it was seen working

Run the check on `main` after the merge, and use the changed part the way a user does.
