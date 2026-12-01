using System;
using CorteLaserCNC.Audio;
using UnityEngine;

namespace CorteLaserCNC.UI
{
    // Controla el tutorial interactivo paso a paso dentro del simulador
    public class TutorialManager : MonoBehaviour
    {
        // Datos de un paso individual del tutorial
        [Serializable]
        public class TutorialStepData
        {
            public string StepBadge;
            public string Title;
            public string Description;
            public int TargetTabIndex;
        }

        [Header("Referencias UI del Overlay de Tutorial")]
        public GameObject TutorialOverlayRoot;
        public UnityEngine.UI.Image LogoVidoretTutorialImage;
        public UnityEngine.UI.Text TxtStepBadge;
        public UnityEngine.UI.Text TxtStepTitle;
        public UnityEngine.UI.Text TxtStepDescription;
        public UnityEngine.UI.Button BtnPrevStep;
        public UnityEngine.UI.Button BtnNextStep;
        public UnityEngine.UI.Text TxtNextButtonLabel;
        public UnityEngine.UI.Button BtnSkipTutorial;

        [Header("Referencia al Controlador HMI Principal")]
        public CNCHMIController HMIController;

        private int _currentStepIndex = 0;
        private readonly TutorialStepData[] _steps = new[]
        {
            new TutorialStepData
            {
                StepBadge = "PASO 1 DE 5 — NAVEGACIÓN 3D",
                Title = "1. Bienvenida y Control de Cámara Industrial",
                Description =
                    "Bienvenido al Simulador Oficial <b>DISEÑOS VIDORET — CNC Laser Studio v2.6</b>.\n\n" +
                    "• Mantenga presionado el <b>CLIC DERECHO</b> del mouse y arrastre para orbitar libremente alrededor de la máquina CNC Diseños Vidoret y la nave metalúrgica.\n" +
                    "• Gire la <b>RUEDA DEL MOUSE</b> para acercar o alejar el zoom sobre la boquilla y la cama de rejillas dentadas (<i>Slat Bed</i>).\n" +
                    "• Use los botones superiores (<b>Vista 3D</b>, <b>Planta 2D</b>, <b>Chispas</b> y <b>Cabezal</b>) para cambiar de ángulo instantáneamente.",
                TargetTabIndex = 0
            },
            new TutorialStepData
            {
                StepBadge = "PASO 2 DE 5 — PESTAÑA [1. PIEZA Y CHAPA]",
                Title = "2. Selección de Chapa SQLite y Geometría CAD/CAM",
                Description =
                    "En la pestaña <b>[1. PIEZA Y CHAPA]</b> del panel derecho:\n\n" +
                    "• Seleccione el <b>Material</b> (SAE 1010, Inox AISI 304 o Aluminio 5052) y el <b>Espesor Comercial BWG</b> precargados en la base de datos SQLite.\n" +
                    "• Elija la figura a mecanizar (ej. <b>Brida Rectangular con Agujeros Internos</b> o el <b>Monograma Oficial 'dv' Diseños Vidoret</b>) y defina sus medidas en milímetros.\n" +
                    "• <b>Regla de Oro CAM:</b> La máquina siempre cortará primero todos los <b>agujeros internos</b> y al final el <b>perímetro exterior</b>.",
                TargetTabIndex = 0
            },
            new TutorialStepData
            {
                StepBadge = "PASO 3 DE 5 — PESTAÑA [2. PARÁMETROS LÁSER]",
                Title = "3. Ajuste de Parámetros Termodinámicos en Tiempo Real",
                Description =
                    "En la pestaña <b>[2. PARÁMETROS LÁSER]</b> del panel derecho:\n\n" +
                    "• Ajuste los Sliders grandes o los botones <b>[ − ]</b> y <b>[ + ]</b> de <b>Potencia (500–6000 W)</b>, <b>Velocidad (5–150 mm/s)</b> y <b>Presión de Gas (1–20 Bar)</b>.\n" +
                    "• Puede modificar estos valores <b>EN VIVO mientras la máquina está cortando</b> para comprobar cómo varía la ecuación física:\n" +
                    "  <color=#22C55E><b>E_efectiva = (Potencia × η × FactorGas) / (Velocidad × Espesor)</b></color>",
                TargetTabIndex = 1
            },
            new TutorialStepData
            {
                StepBadge = "PASO 4 DE 5 — FÍSICA DE CORTE Y CHISPAS",
                Title = "4. Interpretación Visual en la Chapa y Chispas 3D",
                Description =
                    "Observe la barra inferior de telemetría y la chapa metálica durante el corte:\n\n" +
                    "• <color=#22C55E><b>CORTE ÓPTIMO:</b></color> Trazo negro profundo (Kerf 0.15–0.25 mm) y las chispas <b>atraviesan la chapa hacia abajo</b> entre las rejillas.\n" +
                    "• <color=#FACC15><b>SIN PERFORACIÓN:</b></color> Si sube demasiado la velocidad o baja la potencia, queda una marca gris superficial y las chispas <b>rebotan hacia arriba</b>.\n" +
                    "• <color=#EF4444><b>SOBREQUEMADO / ESCORIA:</b></color> Si hay exceso de energía, el trazo se ensancha con un <b>borde rojo incandescente (Zona HAZ)</b>.",
                TargetTabIndex = 1
            },
            new TutorialStepData
            {
                StepBadge = "PASO 5 DE 5 — PESTAÑA [3. REGISTRO DB]",
                Title = "5. Base de Datos Relacional SQLite y Exportación CSV",
                Description =
                    "En la pestaña <b>[3. REGISTRO DB]</b> del panel derecho:\n\n" +
                    "• Cada ciclo de corte y cada cambio de parámetro realizado en vivo queda registrado automáticamente en la tabla <b>Historial_Ensayos_Corte</b>.\n" +
                    "• Presione el botón <b>EXPORTAR Y ABRIR CARPETA CSV / SQLITE</b> para inspeccionar los archivos <b>.db</b> y <b>.csv</b> de <b>Diseños Vidoret</b>.\n" +
                    "• ¡Ya está listo! Presione el botón gigante verde <b>▶ INICIAR CORTE</b> abajo a la derecha.",
                TargetTabIndex = 2
            }
        };

        private void Start()
        {
            if (BtnPrevStep != null)
                BtnPrevStep.onClick.AddListener(PreviousStep);
            if (BtnNextStep != null)
                BtnNextStep.onClick.AddListener(NextStep);
            if (BtnSkipTutorial != null)
                BtnSkipTutorial.onClick.AddListener(CloseTutorial);
        }

        // Abre la ventana del tutorial desde el primer paso
        public void StartTutorial()
        {
            CNCAudioManager.Instance?.PlayUIClick();
            _currentStepIndex = 0;
            if (TutorialOverlayRoot != null)
                TutorialOverlayRoot.SetActive(true);

            if (HMIController != null)
                HMIController.SetFreeViewMode(false);

            RenderCurrentStep();
        }

        // Avanza al siguiente paso o finaliza el tutorial
        public void NextStep()
        {
            CNCAudioManager.Instance?.PlayUIClick();
            if (_currentStepIndex < _steps.Length - 1)
            {
                _currentStepIndex++;
                RenderCurrentStep();
            }
            else
            {
                CloseTutorial();
            }
        }

        // Regresa al paso anterior del tutorial
        public void PreviousStep()
        {
            CNCAudioManager.Instance?.PlayUIClick();
            if (_currentStepIndex > 0)
            {
                _currentStepIndex--;
                RenderCurrentStep();
            }
        }

        // Oculta la ventana del tutorial
        public void CloseTutorial()
        {
            CNCAudioManager.Instance?.PlayUIClick();
            if (TutorialOverlayRoot != null)
                TutorialOverlayRoot.SetActive(false);
        }

        // Muestra en pantalla los textos del paso actual y cambia de pestaña
        private void RenderCurrentStep()
        {
            TutorialStepData step = _steps[_currentStepIndex];

            if (TxtStepBadge != null) TxtStepBadge.text = step.StepBadge;
            if (TxtStepTitle != null) TxtStepTitle.text = step.Title;
            if (TxtStepDescription != null) TxtStepDescription.text = step.Description;

            if (BtnPrevStep != null)
                BtnPrevStep.interactable = _currentStepIndex > 0;

            if (TxtNextButtonLabel != null)
            {
                TxtNextButtonLabel.text = (_currentStepIndex == _steps.Length - 1)
                    ? "<b>✔ FINALIZAR TUTORIAL</b>"
                    : "<b>SIGUIENTE PASO  ▶</b>";
            }

            if (HMIController != null && step.TargetTabIndex >= 0)
            {
                HMIController.SwitchRightPanelTab(step.TargetTabIndex);
            }
        }
    }
}
