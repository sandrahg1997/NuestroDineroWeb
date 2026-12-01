import Money from "@/components/Money";
import type { InterestForecast } from "@/lib/interest-forecast";
import Link from "next/link";

const longDate = (value: string) =>
  new Date(`${value}T12:00:00`).toLocaleDateString("es-ES", { day: "numeric", month: "long", year: "numeric" });

export default function InterestForecastCard({
  forecast,
  periodLabel,
}: {
  forecast: InterestForecast;
  periodLabel: string;
}) {
  const { close, year } = forecast;
  return (
    <section className="card forecast-card">
      <div className="forecast-main">
        <span className="eyebrow">Previsión de cierre · {periodLabel}</span>
        <p className={`forecast-value ${close.balance >= 0 ? "income" : "expense"}`}>
          <Money value={close.balance} strong />
        </p>
        <p className="subtitle">
          Dinero estimado en la cuenta el {longDate(close.date)}. El periodo generará unos{" "}
          <strong className="income">
            <Money value={forecast.periodInterest} />
          </strong>{" "}
          de intereses netos.
        </p>
        <p className="subtitle forecast-note">
          Suponiendo que cada mes entran <Money value={forecast.monthly} />,{" "}
          {forecast.source === "current" ? "como este mes" : "como el mes pasado (este aún no tiene ingresos)"}.{" "}
          <Link href="/remuneracion">Ver el detalle diario</Link>
        </p>
      </div>
      <dl className="forecast-breakdown">
        <div>
          <dt>En la cuenta hoy</dt>
          <dd>
            <Money value={forecast.balanceToday} />
          </dd>
        </div>
        {close.income > 0 && (
          <div>
            <dt>Ingresos previstos</dt>
            <dd className="income">
              +<Money value={close.income} />
            </dd>
          </div>
        )}
        {close.expense > 0 && (
          <div>
            <dt>Gastos ya programados</dt>
            <dd className="expense">
              −<Money value={close.expense} />
            </dd>
          </div>
        )}
        <div>
          <dt>Intereses que se cobran hasta el cierre</dt>
          <dd className="income">
            +<Money value={close.paid} />
          </dd>
        </div>
        <div>
          <dt>
            Dentro de 12 meses
            <small>
              {" "}
              (<Money value={year.earned} /> generados)
            </small>
          </dt>
          <dd>
            <Money value={year.balance} />
          </dd>
        </div>
      </dl>
    </section>
  );
}
