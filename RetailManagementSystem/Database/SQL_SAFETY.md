# SQL safety instructions

The user-supplied full SQL file contains a `TESTING ONLY` section that executes DELETE statements against alerts, sale_items, sales, stock_movements, inventory, products and categories. Never execute the full file against a database containing real store data.

For an empty database, use the schema-only `00_OriginalSchema_Reference.sql`. For an existing database, preserve it and run only the additive scripts after backup:

1. `01_AdditiveSetup.sql` — creates sequences/default constraints for the original manually-keyed IDs and adds payment metadata columns.
2. `02_FeaturesAndIdentity.sql` — adds the new feature tables, Identity tables and alert acknowledgement columns.

Both additive scripts are intended to be idempotent for their create/add operations and do not delete existing business rows. Still, test against a restored copy first and verify row counts/IDs. The scripts target `Market_El3omda_w_4orakaoh`; confirm the target before execution.
