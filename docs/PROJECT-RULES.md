# OnBazr: Project Rules

The working rules for everyone, people and AI assistants, who changes this project.

## Shipping

* Work on the `Dev` branch and push there first.
* Never merge to `master` without explicit instruction, because `master` deploys automatically.
* Never reset or force-push without asking.
* Make small commits in the conventional style: `feat`, `fix`, `docs`, `test`.
* Stage only the files you changed. Other work may be in progress in the same folder.
* Build, test and verify before calling work finished. Report failures and skipped steps honestly.
* Do not stop another person's or session's build. Wait for it.

## Copy

* No em dashes, and no spaced hyphens used as dashes, in site copy or code strings.
* Never invent facts: clients, testimonials, prices or guarantees.
* Do not suggest a company track record that a new business does not have.
* No guaranteed outcomes. No partner names unless the owner has said so.
* Use exact contact details and the canonical domain.
* Save wording corrections as rules.

## SEO

* One canonical host everywhere.
* Each page has a unique title (about 60 characters), meta description, canonical link, Open Graph and Twitter tags, and JSON-LD.
* Single page apps get static HTML for each route, generated with plain Node.
* Sitemaps take last modified dates from Git. Utility pages are `noindex`.
* Missing pages return a real 404.
* Keywords describe what is really offered.

## Engineering

* Values that change often (dates, fees, text) are editable by an admin or kept in one configuration file.
* Health checks make no database calls.
* No secrets in the repository. Never read or print secret values.
* Tests do not depend on today's date.
* Pin runtime versions, for example the .NET LTS release.
* Watch cloud free plan limits.

## Working style

* Start with a short plan and keep the task list visible.
* Check claims against the real code.
* Finish the job end to end.
* Ask only for decisions that belong to the owner: approach, production changes, anything public or hard to undo.
* Delete only clearly temporary files.
* Record lasting preferences so they are not repeated.
