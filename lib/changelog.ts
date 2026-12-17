export type ChangelogEntry = {
  version: string;
  date: string;
  items: string[];
};

// Añade una entrada nueva arriba del todo cada vez que publiques una mejora o corrección.
// `version` debe ser único y ordenable (usamos fecha YYYY-MM-DD); `date` es el texto que se muestra.
export const changelog: ChangelogEntry[] = [
  {
    version: "2026-12-17",
    date: "17 de diciembre de 2026",
    items: [
      "Nuevo: calendario propio para elegir fechas, con «Hoy» y «Ayer», teclado y, en el móvil, una hoja que sube desde abajo. En los filtros y en Periodos, «Desde» y «Hasta» se limitan entre sí y se marca el tramo.",
      "Nuevo: en Pendientes puedes añadir un concepto y una nota antes de confirmar. La nota aparece en el movimiento.",
      "Nuevo: en Pendientes, confirmar o descartar un pago se puede deshacer durante unos segundos.",
      "Mejorado: en Inicio, «Recurrentes por cobrar» e «Ingresos recurrentes por llegar» llevan a Recurrentes.",
      "Corregido: al cambiar de espacio ya no se quedan categorías, filtros ni formularios del espacio anterior.",
      "Corregido: escribir «1.200» en un importe ya cuenta como 1.200 € (antes se leía como 1,20 €). También al importar un Excel con importes en formato español.",
      "Corregido: en Histórico, «mismo periodo del año pasado» ya no se corre un día.",
      "Mejorado: si una pantalla no consigue cargar sus datos, ahora ofrece «Reintentar» en vez de mostrarse vacía.",
    ],
  },
  {
    version: "2026-12-01.5",
    date: "1 de diciembre de 2026",
    items: ["Mejorado: en las cuentas remuneradas, Inicio ya no muestra la previsión de cierre."],
  },
  {
    version: "2026-12-01.3",
    date: "1 de diciembre de 2026",
    items: [
      "Nuevo: en los filtros de Movimientos puedes excluir una categoría. La lista, los totales y el Excel dejan fuera sus movimientos.",
    ],
  },
  {
    version: "2026-12-01.2",
    date: "1 de diciembre de 2026",
    items: [
      "Nuevo: cuenta remunerada. Actívala en Ajustes («¿Es cuenta remunerada?») con tu día de pago, TIN o TAE y retención. En «Remuneración» verás el interés estimado de cada día y, en cada fecha de pago, un borrador que solo pasa a Movimientos cuando lo aceptas.",
    ],
  },
  {
    version: "2026-12-01",
    date: "1 de diciembre de 2026",
    items: [
      "Corregido: en Categorías ya puedes eliminar cualquier categoría del espacio, también las iniciales. Antes de borrar te avisamos de lo que cambia: los movimientos quedan sin categoría y se borran sus presupuestos.",
      "Mejorado: el concepto ya no es obligatorio en movimientos ni en recurrentes. Si lo dejas vacío se usa el comercio, la categoría o «Gasto»/«Ingreso».",
      "Nuevo: edita el nombre y el icono de tus categorías.",
      "Nuevo: al eliminar una categoría puedes pasar sus movimientos a otra.",
      "Nuevo: en Movimientos ves siempre arriba lo gastado, lo ingresado y la diferencia, también en el móvil.",
      "Mejorado: en el móvil, la barra de abajo muestra Pendientes y Recurrentes. Categorías y Escanear están en «Más».",
      "Quitado: las secciones Reunión y Retos, con sus avisos en Inicio y en el informe semanal. El informe del periodo sigue en Periodos.",
    ],
  },
  {
    version: "2026-11-29",
    date: "29 de noviembre de 2026",
    items: [
      "Nuevo: en Inicio, bajo el balance, ves cómo cerró el periodo anterior (ingresos menos gastos). Al pulsarlo se abre ese periodo.",
      "Nuevo: exportar a Excel desde más sitios. El Informe del periodo (resumen, categorías, presupuestos, mayores gastos, comercios y todos los movimientos), Presupuestos, Recurrentes y Objetivos de ahorro (con el historial de aportaciones) tienen su botón «Exportar Excel».",
    ],
  },
  {
    version: "2026-11-28",
    date: "28 de noviembre de 2026",
    items: [
      "Nuevo: botón «Exportar» en Movimientos. Descarga en Excel justo lo que estás viendo, con la búsqueda y los filtros que hayas puesto (tipo, categoría, importe, fechas). Incluye una hoja «Resumen» con los totales y los filtros aplicados.",
    ],
  },
  {
    version: "2026-11-27",
    date: "27 de noviembre de 2026",
    items: [
      "Nuevo: tu objetivo de ahorro más cercano aparece en Inicio, con su progreso y lo que toca apartar al mes. En la Reunión del mes hay un apartado de objetivos para decidir cuánto aportáis, con un botón para apuntarlo.",
      "Nuevo: filtros guardados en Movimientos. Pon una búsqueda y filtros, pulsa «Guardar filtro» y vuelve a él con un toque. «Este mes», «Este año» y «Últimos 30 días» se recalculan solos. Se guardan en cada dispositivo.",
      "Nuevo: en Movimientos puedes filtrar por importe (desde / hasta) y por «Sin categoría», y elegir fechas rápidas sin buscar el periodo.",
      "Nuevo: informe del periodo para guardar en PDF o imprimir (botón «Informe PDF» en la Reunión y «Informe» en Periodos): resumen, gasto por categoría, presupuestos, mayores gastos, comercios, objetivos y acuerdos.",
    ],
  },
  {
    version: "2026-11-26",
    date: "26 de noviembre de 2026",
    items: [
      "Nuevo: Objetivos de ahorro. Crea una meta compartida (un viaje, un colchón, una reforma…) con su cantidad y, si quieres, una fecha. Apuntad lo que vais apartando y verás el progreso y cuánto hay que guardar al mes para llegar a tiempo. Es un apunte aparte: no afecta a vuestros gastos ni ingresos.",
      "Nuevo: sin conexión. La app guarda las pantallas que vas abriendo y, si te quedas sin cobertura, te enseña la última versión con un aviso de cuándo son esos datos. Solo se puede consultar: para guardar cambios hace falta conexión. Al cerrar sesión se borran de ese dispositivo.",
      "Nuevo: copia de seguridad. En Ajustes puedes descargar todo el espacio en un fichero y restaurarlo cuando quieras. Al restaurar solo se añade lo que falte; nunca se borra ni se cambia nada.",
    ],
  },
  {
    version: "2026-11-25",
    date: "25 de noviembre de 2026",
    items: [
      "Nuevo: nombres de comercio limpios. Los pagos con Apple Pay llegan como «MERCADONA ARANDA 0123» y ahora se guardan como «Mercadona Aranda». Si lo renombras al confirmar, la app lo recuerda para los siguientes pagos de ese comercio.",
      "Nuevo: recordatorio de pagos sin confirmar. Si llevas dos días con pagos en Pendientes, te avisamos, y luego cada tres días mientras sigan ahí.",
    ],
  },
  {
    version: "2026-11-24",
    date: "24 de noviembre de 2026",
    items: [
      "Nuevo: confirma de golpe. En Pendientes, «Confirmar listos» guarda todos los pagos que ya traen categoría y no parecen repetidos. En el móvil, desliza un pago hacia la izquierda para confirmarlo o descartarlo.",
      "Nuevo: comercios que se guardan solos. Al confirmar un pago puedes marcar «Guardar siempre sin preguntar»; los siguientes pagos de ese comercio irán directos a Movimientos. Se puede deshacer en Ajustes › Pagos con Apple Pay.",
      "Nuevo: si un pago llega pero no se puede leer, te avisamos y queda en Pendientes para añadirlo a mano, en vez de perderse.",
      "Mejorado: el aviso de posible duplicado ahora compara también el comercio y mira un día antes y después, así que dos compras distintas con el mismo importe no se marcan por error.",
      "Nuevo: Inicio te avisa de cuántos pagos tienes por confirmar, y en Pendientes se ve quién hizo cada pago.",
    ],
  },
  {
    version: "2026-11-23",
    date: "23 de noviembre de 2026",
    items: [
      "Nuevo: pagos con Apple Pay en Pendientes. Cada pago llega solo a una bandeja, con el comercio, el importe y una categoría sugerida, y lo confirmas con un toque (o lo descartas). Si ya lo habías apuntado, te avisamos de que puede estar repetido. Se activa en Ajustes › Pagos con Apple Pay, con un atajo en cada iPhone.",
    ],
  },
  {
    version: "2026-11-04",
    date: "4 de noviembre de 2026",
    items: [
      "Cambiado: los movimientos vuelven a ordenarse por su fecha, de más reciente a más antiguo. Si hoy apuntas un gasto de octubre, aparece en octubre.",
      "Nuevo: en el ordenador, pulsa la cabecera de una columna de Movimientos (Fecha, Concepto, Categoría, Tipo o Importe) para ordenar de forma ascendente, y otra vez para invertir el orden. En el móvil tienes las mismas opciones en Filtros › Ordenar.",
      "Corregido: en el móvil, el menú ⋮ de cada movimiento no dejaba ver las opciones Editar y Eliminar.",
      "Corregido: los filtros de Movimientos salen siempre cerrados y ya no vuelven solos después de quitarlos. Si hay alguno activo, lo verás en el número del botón Filtros.",
    ],
  },
  {
    version: "2026-11-02",
    date: "2 de noviembre de 2026",
    items: [
      "Nuevo: en Histórico › Periodo a periodo, marca los periodos que quieras y verás la suma de sus ingresos, gastos y la diferencia, la media por periodo y qué parte de lo ingresado habéis ahorrado. La selección se recuerda en cada dispositivo.",
      "Cambiado: el informe semanal llega ahora los lunes a las 20:00 en lugar del domingo, y resume la semana completa que acaba de terminar (de lunes a domingo). Puedes desactivarlo en Ajustes › Notificaciones.",
      "Cambiado: los listados se ordenan de mayor a menor importe: movimientos (puedes volver a ordenarlos por fecha en los filtros), recurrentes, presupuestos y la comparativa por categoría del Histórico.",
    ],
  },
  {
    version: "2026-10-28",
    date: "28 de octubre de 2026",
    items: [
      "Nuevo aspecto: OurMoney estrena icono (dos monedas en dorado sobre ciruela) y una estética más sobria y elegante en toda la app, en modo claro y oscuro. Si la tienes instalada en el iPhone, bórrala de la pantalla de inicio y vuelve a añadirla desde Safari para ver el icono nuevo.",
      "Mejorado: el saldo de Inicio es más limpio y legible, con los céntimos en pequeño. Arriba eliges qué periodo ver (con las flechas o tocando su nombre) sin cambiar el periodo activo de los dos, y la comparación de gasto es con el periodo anterior.",
      "Mejorado: gráficos y barras de presupuesto con colores más suaves y sin brillos.",
    ],
  },
  {
    version: "2026-10-27",
    date: "27 de octubre de 2026",
    items: [
      "Arreglado: en el móvil, la lista de Recurrentes no se veía. Ahora aparece con su importe, cuándo toca (Hoy, Mañana, En 3 días…) y botones para pausar, editar o borrar.",
      "Mejorado: Recurrentes más compacto en el móvil, ordenado por próximo cobro y con los pausados aparte. El botón + de esa pantalla crea un recurrente.",
      "Nuevo: aviso de próximos cobros. La mañana de antes te avisamos de lo que se cobra («Mañana se cobra la hipoteca (850 €)»). Puedes desactivarlo en Ajustes › Notificaciones.",
    ],
  },
  {
    version: "2026-10-02",
    date: "2 de octubre de 2026",
    items: [
      "Nuevo: notificaciones en el móvil. Actívalas en Ajustes y te avisaremos cuando tu pareja añada un gasto o ingreso («Nacho ha añadido un gasto de 60 € en Mercadona») y cada domingo con el informe de la semana: lo gastado frente a la semana anterior, dónde más, cómo va el presupuesto y vuestros retos. En iPhone, instala antes la app en la pantalla de inicio.",
      "Nuevo: previsión de cierre en Inicio. Cuenta tu balance actual, los recurrentes que aún faltan por llegar y tu ritmo de gasto del día a día para decirte con cuánto terminaréis el periodo.",
      "Nuevo: Reunión del mes. Un resumen para revisar el periodo juntos: qué fue bien, dónde os pasasteis, hasta tres propuestas concretas y un espacio para apuntar vuestros acuerdos, que veréis en la siguiente reunión.",
      "Nuevo: Retos en pareja. Semana sin comida a domicilio, fin de semana de gasto cero, café en casa… o uno a vuestra medida. La app sigue vuestra racha de días limpios y estima lo que estáis ahorrando.",
    ],
  },
  {
    version: "2026-09-29",
    date: "29 de septiembre de 2026",
    items: [
      "Nuevo: en Recurrentes, un resumen con el gasto e ingreso recurrente mensual (normalizando semanales y anuales a su equivalente al mes) y cuántos tienes activos.",
      "Nuevo: en Inicio, un dato destacado con lo que tienes comprometido al mes en gastos recurrentes activos.",
    ],
  },
  {
    version: "2026-09-09",
    date: "9 de septiembre de 2026",
    items: [
      "Nuevo: en Histórico, comparativa de gasto por categoría entre periodos. Elige un periodo y compáralo con el anterior, con la media de los 3 previos o con el mismo periodo del año pasado; la lista se ordena por mayor recorte, marca categorías nuevas o abandonadas, muestra la mini-tendencia de los últimos periodos y puedes filtrar solo recortes o solo subidas. Pulsa cualquier fila para ver sus movimientos.",
      "Mejora: el Histórico ahora se agrupa por tus periodos (con su nombre) en lugar de por meses naturales, para que cuadre con periodos de nómina a nómina o de cualquier duración.",
      'Mejora: al añadir un movimiento, "Guardar y añadir otro" para meter varios seguidos, la categoría se sugiere sola a partir del comercio, y accesos rápidos a tus categorías más usadas.',
      "Mejora: gráficas y tooltips se adaptan al tema claro/oscuro, y la app carga notablemente más rápido al navegar entre pantallas.",
    ],
  },
  {
    version: "2026-08-30",
    date: "30 de agosto de 2026",
    items: [
      "Corregido: los movimientos recurrentes (hipoteca, nómina, suscripciones…) ahora se generan solos cuando llega su fecha, tanto al abrir la app como mediante una tarea diaria automática. Antes había que crearlos a mano.",
      "Mejora: la exportación e importación de movimientos en Ajustes ahora usa Excel (.xlsx) en lugar de CSV, así se abre directamente en Excel, Numbers o Google Sheets sin problemas de acentos ni separadores. El tipo se muestra como Gasto/Ingreso, las fechas como fecha real, y al importar se te pide confirmación indicando cuántos movimientos se añadirán.",
      'Mejora: los avisos y confirmaciones de la app (incluidos los borrados con "escribe ELIMINAR") ahora aparecen integrados en la interfaz en vez de como ventanas del navegador. Los errores no desaparecen solos y se pueden cerrar.',
      'Mejora: pantalla propia de "Sin conexión" al abrir la app instalada sin internet, y varios ajustes de seguridad.',
      "Nuevo: selector de tema claro / oscuro / automático en el menú lateral.",
      'Nuevo: atajos de rango en el Inicio ("Este mes", "Mes pasado", "Últimos 30 días").',
      "Mejora: los campos de importe muestran el símbolo € y se ajustan a dos decimales al salir del campo; las pantallas sin datos ahora explican qué hacer y llevan un botón directo.",
    ],
  },
  {
    version: "2026-08-26",
    date: "26 de agosto de 2026",
    items: [
      "Nuevo: página Histórico con la evolución mensual de tus gastos e ingresos de siempre, con filtro por categoría, totales acumulados y una previsión de los próximos 3 meses basada en tu media reciente.",
    ],
  },
  {
    version: "2026-08-11",
    date: "11 de agosto de 2026",
    items: [
      "Nuevo: puedes importar movimientos desde un CSV en Ajustes, con el mismo formato que usa la exportación.",
      "Nuevo: puedes cambiar el nombre de cada uno de tus espacios en Ajustes; ahora se distinguen por su nombre en el selector del menú lateral.",
      "Nuevo: puedes eliminar un espacio que ya no uses desde la Zona de peligro en Ajustes.",
      "Nuevo: en Inicio, pulsa en Gastos, Ingresos, tu categoría más gastada o cualquier presupuesto para ir directamente a Movimientos con ese filtro ya aplicado.",
    ],
  },
  {
    version: "2026-08-05-2",
    date: "5 de agosto de 2026",
    items: [
      "Nuevo: puedes recuperar tu contraseña desde la pantalla de inicio de sesión si la olvidas.",
      "Nuevo: en Ajustes puedes eliminar tu cuenta y tus datos personales de forma permanente.",
      "Mejora: pantallas de error más claras si algo falla o si visitas una página que no existe.",
    ],
  },
  {
    version: "2026-08-05",
    date: "5 de agosto de 2026",
    items: [
      "Corregido el presupuesto del periodo en la pantalla de inicio: ahora se calcula bien incluyendo los presupuestos por categoría (antes solo contaba el presupuesto general y por eso podía parecer que no tenías ninguno configurado).",
    ],
  },
];
