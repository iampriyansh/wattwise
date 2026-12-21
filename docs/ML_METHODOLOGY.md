# ML methodology and result interpretation

## Thermal digital twin

For each hourly row, Ridge regression with `alpha=0.01` models indoor temperature change from outdoor-to-indoor temperature difference, occupants, a deterministic solar proxy, and HVAC energy. Its coefficients are checked for a plausible cooling direction and bounded outdoor exchange before the model is accepted. A second Ridge model estimates residual base demand after subtracting HVAC and lighting from total energy, using occupants and solar proxy.

The forecast model is `HistGradientBoostingRegressor` with a fixed seed and 100 boosting iterations. Features are cyclical hour encoding, outdoor temperature, and occupants. It predicts total hourly energy independently of the thermal simulation.

## Training and evaluation

Rows are kept in chronological order. The first 60% fit candidate models, the next 20% select Ridge regularization and gradient-boosting iteration count, and the final 20% are an untouched test set. Selected models are refit on the first 80% before final evaluation. Thermal one-hour predictions and total-energy predictions are evaluated with:

- **MAE:** average absolute prediction error, in °C for temperature and kWh for energy.
- **RMSE:** square root of mean squared error; larger errors count more heavily.
- **R²:** variance explained relative to the holdout mean; it can be negative when the model is worse than that mean baseline.

The energy model is also compared with a constant training-mean baseline. Metrics shown by the application describe the chosen dataset and split only. They are not proof of campus accuracy or generalization to another season/building.

## ASHRAE workflow

The user supplies competition meter records, filtered to one building and electricity meter (`meter=0`), plus weather rows for that building's metadata site. Matching timestamps are joined, non-finite and negative meter readings are removed, and observations use the same chronological 60/20/20 train/validation/test split. Validation selects boosting iteration count. A separate gradient boosting model uses hour, weekday, and air temperature. The report includes MAE, RMSE, and R² against the mean of the 80% fit period.

ASHRAE does not provide the indoor temperature, occupancy, or HVAC/lighting submeters needed to identify this project's thermal dynamics. It therefore feeds a separate meter forecast and does not overwrite the thermal twin. Competition data is not bundled; users must obtain it under the competition's terms.

## HVAC optimization

The scenario predicts a 24-hour outdoor profile and occupancy schedule. The existing policy is retained as a candidate. Other candidates vary cooling target in half-degree increments, HVAC start/end windows, and occupancy-aware lighting. Ranking is lexicographic: occupied violation hours first, violation degree-hours second, then energy, with schedule duration as a tie-breaker. Estimated cost and carbon changes multiply the simulated energy difference by user-entered factors.

This is a discrete deterministic search under a simplified single-zone model. It does not model humidity, equipment cycling, multi-zone interaction, real weather, tariffs, or safety interlocks. An operator must not connect its recommendation directly to building controls without engineering validation.
