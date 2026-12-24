# Architecture Decision Records

Architecture Decision Records capture durable decisions for changes that
affect project boundaries, shared state ownership, plugin API compatibility,
configuration/storage formats, migrations, or platform security boundaries.

The maintenance process describes when an ADR is required and how to mark data
migrations in the [maintenance process](../maintenance.md).

## Process

1. Copy [`template.md`](template.md) to `NNNN-short-title.md` using the next
   sequential number.
2. Set the status to `Proposed` while the decision is under review.
3. Link the ADR from the related issue or pull request.
4. Once accepted, update the status to `Accepted`. Later decisions that replace
   it should add a new ADR and mark the old one `Superseded` with a link.

## Index

- [ADR-0001: Assembly boundaries and plugin API composition](0001-assembly-boundaries.md)
