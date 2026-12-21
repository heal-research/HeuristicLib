import DefaultTheme from "vitepress/theme";
import type { Theme } from "vitepress";
import { h } from "vue";
import AnalysisChoice from "./figures/AnalysisChoice.vue";
import CacheLimitOrder from "./figures/CacheLimitOrder.vue";
import CapacityBars from "./figures/CapacityBars.vue";
import ChoiceGranularity from "./figures/ChoiceGranularity.vue";
import CompositionTrees from "./figures/CompositionTrees.vue";
import ConceptFlow from "./figures/ConceptFlow.vue";
import ConfigurationExecutors from "./figures/ConfigurationExecutors.vue";
import ConfigurationExchange from "./figures/ConfigurationExchange.vue";
import ConfigurationRoutes from "./figures/ConfigurationRoutes.vue";
import CycleSharing from "./figures/CycleSharing.vue";
import DominanceRegions from "./figures/DominanceRegions.vue";
import EncodingGallery from "./figures/EncodingGallery.vue";
import ExperimentGrid from "./figures/ExperimentGrid.vue";
import ExpressionFit from "./figures/ExpressionFit.vue";
import ForkTree from "./figures/ForkTree.vue";
import GaGeneration from "./figures/GaGeneration.vue";
import HlFigure from "./figures/HlFigure.vue";
import InvariantCheck from "./figures/InvariantCheck.vue";
import LayerStack from "./figures/LayerStack.vue";
import LineChart from "./figures/LineChart.vue";
import ModelDiagram from "./figures/ModelDiagram.vue";
import ObservationFlow from "./figures/ObservationFlow.vue";
import OperatorStreams from "./figures/OperatorStreams.vue";
import RunLifecycle from "./figures/RunLifecycle.vue";
import ScatterChart from "./figures/ScatterChart.vue";
import StreamIsolation from "./figures/StreamIsolation.vue";
import TourPanels from "./figures/TourPanels.vue";
import ExampleFile from "./ExampleFile.vue";
import PageTrail from "./PageTrail.vue";
import PageLookup from "./PageLookup.vue";
import VersionBadge from "./VersionBadge.vue";
import WrapperOrder from "./figures/WrapperOrder.vue";
import "./custom.css";
import "./figures/figures.css";

export default {
    extends: DefaultTheme,
    Layout: () =>
        h(DefaultTheme.Layout, null, {
            "doc-before": () => h(PageTrail),
            "nav-bar-content-after": () => h(VersionBadge),
        }),
    enhanceApp({ app }) {
        app.component("AnalysisChoice", AnalysisChoice);
        app.component("CacheLimitOrder", CacheLimitOrder);
        app.component("CapacityBars", CapacityBars);
        app.component("ChoiceGranularity", ChoiceGranularity);
        app.component("CompositionTrees", CompositionTrees);
        app.component("ConceptFlow", ConceptFlow);
        app.component("ConfigurationExecutors", ConfigurationExecutors);
        app.component("ConfigurationExchange", ConfigurationExchange);
        app.component("ConfigurationRoutes", ConfigurationRoutes);
        app.component("CycleSharing", CycleSharing);
        app.component("DominanceRegions", DominanceRegions);
        app.component("EncodingGallery", EncodingGallery);
        app.component("ExampleFile", ExampleFile);
        app.component("ExperimentGrid", ExperimentGrid);
        app.component("ExpressionFit", ExpressionFit);
        app.component("ForkTree", ForkTree);
        app.component("GaGeneration", GaGeneration);
        app.component("HlFigure", HlFigure);
        app.component("InvariantCheck", InvariantCheck);
        app.component("LayerStack", LayerStack);
        app.component("LineChart", LineChart);
        app.component("ModelDiagram", ModelDiagram);
        app.component("ObservationFlow", ObservationFlow);
        app.component("OperatorStreams", OperatorStreams);
        app.component("PageLookup", PageLookup);
        app.component("RunLifecycle", RunLifecycle);
        app.component("ScatterChart", ScatterChart);
        app.component("StreamIsolation", StreamIsolation);
        app.component("TourPanels", TourPanels);
        app.component("WrapperOrder", WrapperOrder);
    },
} satisfies Theme;
