using System.Collections.Generic;
using System.Linq;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.UIElements;

namespace DialogueSystem.Editor
{
    // Port with a custom edge listener: dropping an edge on empty space opens the node search.
    public class DialoguePort : Port
    {
        public int OutputIndex { get; private set; }

        private DialoguePort(Direction direction, Capacity capacity)
            : base(Orientation.Horizontal, direction, capacity, typeof(bool)) { }

        public static DialoguePort Create(DialogueGraphView graphView, Direction direction, Capacity capacity, int outputIndex = -1)
        {
            var port = new DialoguePort(direction, capacity) { OutputIndex = outputIndex };
            port.m_EdgeConnector = new EdgeConnector<Edge>(new Listener(graphView));
            port.AddManipulator(port.m_EdgeConnector);
            return port;
        }

        private class Listener : IEdgeConnectorListener
        {
            private readonly DialogueGraphView graphView;

            public Listener(DialogueGraphView _graphView) => graphView = _graphView;

            public void OnDropOutsidePort(Edge edge, Vector2 position)
            {
                if (edge.output is DialoguePort output)
                    graphView.OpenSearch(position, output);
            }

            public void OnDrop(GraphView view, Edge edge)
            {
                // Single capacity ports lose their old edge.
                var toDelete = new List<GraphElement>();
                if (edge.input.capacity == Capacity.Single)
                    toDelete.AddRange(edge.input.connections.Where(e => e != edge));
                if (edge.output.capacity == Capacity.Single)
                    toDelete.AddRange(edge.output.connections.Where(e => e != edge));
                if (toDelete.Count > 0)
                    view.DeleteElements(toDelete);

                var change = new GraphViewChange { edgesToCreate = new List<Edge> { edge } };
                var result = view.graphViewChanged != null ? view.graphViewChanged(change) : change;
                foreach (var created in result.edgesToCreate)
                {
                    view.AddElement(created);
                    created.input.Connect(created);
                    created.output.Connect(created);
                }
            }
        }
    }
}
